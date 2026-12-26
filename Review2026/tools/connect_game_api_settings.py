from pathlib import Path
import re

root=Path(__file__).resolve().parents[2]
assets=root/'RecoveredGarden/ExportedProject/Assets'
p=assets/'Scripts/Assembly-CSharp/Maomao.cs'
s=p.read_text(encoding='utf-8-sig')
s,n=re.subn(r'^\s*public string apiKey\s*=.*?;\s*$', '\n', s, flags=re.M)
assert n==1, 'Expected exactly one legacy credential field'
s=s.replace('private bool isWaitingResponse;', 'private bool isWaitingResponse;\n\tprivate UnityWebRequest pendingRequest;\n\tprivate int conversationVersion;')
s=s.replace('private void Start()\n\t{', '''private void Start()
    {
        GardenApiSettings.SeedDefaults(apiUrl, aiModel);
        if (dialoguePanel) GardenApiSettingsPanel.AttachLauncher(dialoguePanel.transform, true);
        if (npcText) npcText.richText = false;''')
s=s.replace('private void Update()\n\t{', 'private void Update()\n\t{\n        if (GardenApiSettingsPanel.BlockGameplayInput) return;')
s=s.replace('private void StartConversation()\n\t{', 'private void StartConversation()\n\t{\n        conversationVersion++;')
s=s.replace('private void EndConversation()\n\t{', '''private void EndConversation()
    {
        conversationVersion++;
        if (pendingRequest != null) pendingRequest.Abort();
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        isTyping = false;''')
s=s.replace('private void OnSendButtonClick()\n\t{', '''private void OnSendButtonClick()
    {
        if (GardenApiSettingsPanel.BlockGameplayInput) return;
        GardenApiSettings.EnsureLoaded();
        if (!GardenApiSettings.Validate(GardenApiSettings.Endpoint, GardenApiSettings.Model, GardenApiSettings.ApiKey, out _, out var configError))
        {
            if (typingCoroutine != null) StopCoroutine(typingCoroutine);
            isTyping = false;
            if (npcText) npcText.text = configError + " 请先填写 AI 配置。";
            GardenApiSettingsPanel.Open();
            return;
        }''')
start=s.index('\tprivate IEnumerator SendToOpenAI()')
end=s.index('\tprivate IEnumerator ShowLoadingAnimation()',start)
s=s[:start]+'''    private IEnumerator SendToOpenAI()
    {
        var version = conversationVersion;
        isWaitingResponse = true;
        if (loadingPanel) loadingPanel.SetActive(true);
        StartCoroutine(ShowLoadingAnimation());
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
                    else AddNPCMessage("回复格式无法解析，请检查所选服务是否支持 Chat Completions 接口。");
                }
                else
                {
                    // Never echo credentials, request headers or provider response bodies.
                    AddNPCMessage(GardenChatProtocol.ErrorMessage(request.responseCode));
                }
            }
            finally
            {
                pendingRequest = null;
                isWaitingResponse = false;
                if (loadingPanel) loadingPanel.SetActive(false);
            }
        }
    }

    private void OnDestroy()
    {
        if (pendingRequest != null) pendingRequest.Abort();
    }

'''+s[end:]
p.write_bytes(s.replace('\r\n','\n').encode('utf-8'))
for name in ('StartPanel.cs','SettingPanel.cs'):
    p=assets/'Scripts/Assembly-CSharp'/name
    s=p.read_text(encoding='utf-8-sig')
    token='protected override void Init()\n\t{'
    assert token in s
    s=s.replace(token,token+'\n        GardenApiSettingsPanel.AttachLauncher(transform);',1)
    p.write_bytes(s.encode('utf-8'))
p=assets/'Scripts/Assembly-CSharp/TimeManager.cs'
s=p.read_text(encoding='utf-8-sig').replace('private void Update()\n\t{','private void Update()\n\t{\n        if (GardenApiSettingsPanel.BlockGameplayInput) return;',1)
p.write_bytes(s.encode('utf-8'))
count=0
for p in list((assets/'Scenes').glob('*.unity'))+list(assets.rglob('*.prefab')):
    raw=p.read_bytes()
    cleaned,n=re.subn(rb'(?m)^(\s*apiKey:)[^\r\n]*',rb'\1 ',raw)
    if n:
        p.write_bytes(cleaned);count+=n
print('Connected settings; cleared legacy serialized credential fields:',count)
