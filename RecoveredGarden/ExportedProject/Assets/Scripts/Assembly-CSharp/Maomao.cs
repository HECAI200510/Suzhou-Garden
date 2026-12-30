// Garden.Touch.v1
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using Input=GardenTouchInput;
#endif
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class Maomao : MonoBehaviour
{
	[Serializable]
	public class OpenAIRequest
	{
		public string model;

		public List<Message> messages;

		public float temperature;

		public int max_tokens;
	}

	[Serializable]
	public class Message
	{
		public string role;

		public string content;
	}

	[Header("UI References")]
	public GameObject dialoguePanel;

	public TMP_Text npcText;

	public TMP_InputField playerInput;

	public Button sendButton;

	[Header("Loading UI")]
	public GameObject loadingPanel;

	public TMP_Text loadingText;

	public float responseTimeout = 10f;

	[Header("API Settings")]


	public string apiUrl = "https://api.chatanywhere.tech/v1/chat/completions";

	public string aiModel = "gpt-4o-mini";

	[Header("NPC Settings")]
	[TextArea(3, 10)]
	public string npcPersonality = "我是一个友好的NPC。";

	[TextArea(3, 10)]
	public string npcWelcomeMessage = "你好！";

	private bool isWaitingResponse;
	private UnityWebRequest pendingRequest;
	private int conversationVersion;

	private bool isActiveConversation;

	private bool isTyping;
	private bool playerNearby;
	public bool IsPlayerNearby => playerNearby;
    private static Maomao nearby;
    public static bool IsPlayerNearAnyRobot => nearby && nearby.playerNearby;
    private UnityEngine.UI.ScrollRect replies;

    private List<Message> conversationHistory = new List<Message>();

	private Coroutine typingCoroutine;

	private void Start()
    {
        GardenApiSettings.SeedDefaults(apiUrl, aiModel);
        if (dialoguePanel) GardenApiSettingsPanel.AttachLauncher(dialoguePanel.transform, true);
        if (npcText) npcText.richText = false;
		GardenDialoguePresentation.Apply(this);
        if (npcText) replies = npcText.GetComponentInParent<ScrollRect>(true);
		if (dialoguePanel != null)
		{
			dialoguePanel.SetActive(value: false);
		}
		if (loadingPanel != null)
		{
			loadingPanel.SetActive(value: false);
		}
		if (sendButton != null)
		{
			sendButton.onClick.AddListener(OnSendButtonClick);
		}
		if (playerInput != null)
		{
			playerInput.onSubmit.AddListener(delegate
			{
				OnSendButtonClick();
			});
		}
	}

    private void Update()
    {
        // Navigation stops the robot about two metres from the player, outside
        // the small trigger fitted to its body. Use a generous conversation range.
        var player = Move3D.Active;
        if (player && !isActiveConversation)
        {
            var separation = player.transform.position - transform.position;
            bool close = Mathf.Abs(separation.y) < 1.65f &&
                separation.sqrMagnitude <= (playerNearby ? 8.4f : 6.9f);
            if (close && !playerNearby)
            {
                playerNearby = true;
                nearby = this;
            }
            else if (!close && playerNearby)
            {
                playerNearby = false;
                if (nearby == this) nearby = null;
            }
        }
        if (GardenApiSettingsPanel.BlockGameplayInput) return;
        if (!isActiveConversation)
        {
            if (playerNearby && Input.GetKeyDown(KeyCode.B) && GardenUiInput.CanExplore)
                BeginConversation();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            EndConversation();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Return) && playerInput && !playerInput.isFocused)
            playerInput.ActivateInputField();
    }

    private void OnDisable()
    {
        if (nearby == this) nearby = null;
        playerNearby = false;
        if (isActiveConversation) EndConversation();
    }

    private void BeginConversation()
    {
        if (!playerNearby || !dialoguePanel || isActiveConversation || !GardenUiInput.Begin(this,true)) return;
        isActiveConversation = true;
        dialoguePanel.SetActive(true);
        StartConversation();
    }

    private void StartConversation()
	{
        conversationVersion++;
		conversationHistory.Clear();
		conversationHistory.Add(new Message
		{
			role = "system",
			content = npcPersonality
		});
		AddNPCMessage(npcWelcomeMessage);
	}

    private void EndConversation()
    {
        if (!isActiveConversation) return;
        if (GardenApiSettingsPanel.IsOpen) GardenApiSettingsPanel.Close();
        isActiveConversation = false;
        conversationVersion++;
        if (pendingRequest != null) pendingRequest.Abort();
        pendingRequest = null;
        isWaitingResponse = false;
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        isTyping = false;
        SetReady();
        if (playerInput) playerInput.DeactivateInputField();
        if (dialoguePanel) dialoguePanel.SetActive(false);
        if (loadingPanel) loadingPanel.SetActive(false);
        if (npcText) npcText.text = "";
        conversationHistory.Clear();
        GardenUiInput.End(this);
    }

    private void OnSendButtonClick()
    {
        if (GardenApiSettingsPanel.BlockGameplayInput) return;
        if (!isActiveConversation || !playerInput || string.IsNullOrWhiteSpace(playerInput.text) || isWaitingResponse) return;
        if (isTyping && typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            if (npcText) npcText.maxVisibleCharacters = int.MaxValue;
            isTyping = false;
        }
        GardenApiSettings.EnsureLoaded();
        if (!GardenApiSettings.Validate(GardenApiSettings.Endpoint, GardenApiSettings.Model, GardenApiSettings.ApiKey, out _, out var configError))
        {
            if (typingCoroutine != null) StopCoroutine(typingCoroutine);
            isTyping = false;
            if (npcText) npcText.maxVisibleCharacters = int.MaxValue;
            GardenApiSettingsPanel.Explain(configError);
            return;
        }
		if (playerInput != null && !string.IsNullOrWhiteSpace(playerInput.text) && !isWaitingResponse && !isTyping)
		{
			string text = playerInput.text;
			playerInput.text = "";
			AddPlayerMessage(text);
			StartCoroutine(SendToOpenAI());
		}
	}

	private void AddPlayerMessage(string message)
	{
		conversationHistory.Add(new Message
		{
			role = "user",
			content = message
		});
	}

	private void AddNPCMessage(string message)
	{
		if (isActiveConversation)
		{
			conversationHistory.Add(new Message
			{
				role = "assistant",
				content = message
			});
			if (typingCoroutine != null)
			{
				StopCoroutine(typingCoroutine);
			}
			typingCoroutine = StartCoroutine(TypewriterEffect(message));
		}
	}

    private IEnumerator TypewriterEffect(string message)
    {
        if (!npcText) yield break;
        isTyping = true;
        npcText.text = message;
        npcText.maxVisibleCharacters = 0;
        npcText.ForceMeshUpdate();
        Canvas.ForceUpdateCanvases();
        if (replies) { replies.StopMovement(); replies.verticalNormalizedPosition = 1; }
        float chars = 0;
        while (isActiveConversation && chars < npcText.textInfo.characterCount)
        {
            if (!GardenApiSettingsPanel.IsOpen)
            {
                chars += Time.unscaledDeltaTime * 32;
                if (Input.GetKeyDown(KeyCode.Space) && !GardenUiInput.IsTyping) break;
                npcText.maxVisibleCharacters = Mathf.CeilToInt(chars);
            }
            yield return null;
        }
        npcText.maxVisibleCharacters = int.MaxValue;
        isTyping = false;
    }

    private void SetReady()
    {
        if (sendButton)
        {
            sendButton.interactable = true;
            var caption = sendButton.GetComponentInChildren<TMP_Text>();
            if (caption) caption.text = "发 送";
        }
        if (playerInput) playerInput.interactable = true;
        if (loadingPanel) loadingPanel.SetActive(false);
    }

    private void RequestFailed(string message)
    {
        int last = conversationHistory.Count - 1;
        if (last >= 0 && conversationHistory[last].role == "user")
        {
            if (playerInput) playerInput.SetTextWithoutNotify(conversationHistory[last].content);
            conversationHistory.RemoveAt(last);
        }
        GardenApiSettingsPanel.Explain(message);
    }

    private IEnumerator SendToOpenAI()
    {
        var version = conversationVersion;
        isWaitingResponse = true;
        if (sendButton) sendButton.interactable = false;
        if (playerInput) playerInput.interactable = false;
        var caption = sendButton ? sendButton.GetComponentInChildren<TMP_Text>() : null;
        if (caption) caption.text = "稍候";
        var body = GardenChatProtocol.MakeRequest(GardenApiSettings.Model, conversationHistory);
        using (var request = new UnityWebRequest(GardenApiSettings.Endpoint, "POST"))
        {
            pendingRequest = request;
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = Mathf.Clamp(Mathf.CeilToInt(responseTimeout), 5, 120);
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + GardenApiSettings.ApiKey);
            try
            {
                yield return request.SendWebRequest();
                if (version != conversationVersion || !isActiveConversation) yield break;
                if (request.result == UnityWebRequest.Result.Success)
                {
                    if (GardenChatProtocol.TryReadReply(request.downloadHandler.text, out var content)) AddNPCMessage(content);
                    else RequestFailed("未能读懂服务返回的内容");
                }
                else
                {
                    // Never echo credentials, request headers or provider response bodies.
                    RequestFailed(GardenChatProtocol.ErrorMessage(request.responseCode));
                }
            }
            finally
            {
                if (pendingRequest == request)
                {
                    pendingRequest = null;
                    isWaitingResponse = false;
                    SetReady();
                }
            }
        }
    }

    private void OnDestroy()
    {
        if (pendingRequest != null) pendingRequest.Abort();
    }
}
