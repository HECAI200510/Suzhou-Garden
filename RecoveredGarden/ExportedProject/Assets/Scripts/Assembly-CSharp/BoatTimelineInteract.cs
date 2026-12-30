// Garden.Touch.v1
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using Input=GardenTouchInput;
#endif
using System;
using UnityEngine;
using UnityEngine.Playables;

public class BoatTimelineInteract : DualStateObject, IInteractable
{
	[Header("游船演出设置")]
	public PlayableDirector boatDirector;

	public Transform playerSeat;

	public Transform disembarkPoint;

	[Header("视角切换设置")]
	public Camera mainCamera;

	public Camera boatFPCamera;

    private Move3D rider;
    private Transform previousParent;
    private bool riding, controllerWasOn, mainWasOn, boatWasOn;
    private Vector3 embarkPosition;
    private Quaternion embarkRotation;
    private double deadline;
    private RectTransform tripHint;

    public string GetPrompt() => riding ? null : "E 乘船";

    // 登船前保存父节点、脚下位置和摄像机开关。若过场提前停止，也能把玩家送回可操作的位置。
    public void OnInteract()
    {
        if (riding || !boatDirector || !boatDirector.playableAsset || !playerSeat ||
            !Move3D.Active || !GardenUiInput.Begin(this,false)) return;
        rider = Move3D.Active;
        riding = true;
        previousParent = rider.transform.parent;
        embarkPosition = rider.transform.position;
        embarkRotation = rider.transform.rotation;
        controllerWasOn = rider.controller && rider.controller.enabled;
        mainWasOn = mainCamera && mainCamera.gameObject.activeSelf;
        boatWasOn = boatFPCamera && boatFPCamera.gameObject.activeSelf;
        if (controllerWasOn) rider.controller.enabled = false;
        rider.transform.SetParent(playerSeat,true);
        rider.transform.localPosition = Vector3.zero;
        rider.transform.localRotation = Quaternion.identity;
        if (boatFPCamera)
        {
            if (mainCamera) mainCamera.gameObject.SetActive(false);
            boatFPCamera.gameObject.SetActive(true);
        }
        if (!tripHint)
        {
            tripHint = GardenPaper.Layer(transform,"Boat controls",115,false);
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
            GardenPaper.Hint(tripHint,"点船靠岸",174);
#else
            GardenPaper.Hint(tripHint,"Esc 靠岸",174);
#endif
        }
        tripHint.gameObject.SetActive(true);
        boatDirector.stopped += Arrive;
        boatDirector.time = 0;
        boatDirector.Play();
        deadline = Time.unscaledTimeAsDouble + System.Math.Max(5,boatDirector.duration + 3);
    }

    private void Update()
    {
        if (!riding) return;
        if (Input.GetKeyDown(KeyCode.Escape) || Time.unscaledTimeAsDouble >= deadline || !boatDirector)
            Disembark(true);
    }

    // 只有时间轴自然到站才算抵达。禁用组件走另一条下船路径，不能把中断误记为成功过河。
    private void Arrive(PlayableDirector director) => Disembark(true);

    private void Disembark(bool atDock)
    {
        if (!riding) return;
        riding = false;
        if (boatDirector)
        {
            boatDirector.stopped -= Arrive;
            if (boatDirector.state == PlayState.Playing) boatDirector.Stop();
        }
        if (boatFPCamera) boatFPCamera.gameObject.SetActive(boatWasOn);
        if (mainCamera) mainCamera.gameObject.SetActive(mainWasOn);
        if (tripHint) tripHint.gameObject.SetActive(false);
        if (rider)
        {
            rider.transform.SetParent(previousParent,true);
            bool dock = atDock && disembarkPoint;
            rider.WarpToSurface(dock ? disembarkPoint.position : embarkPosition, dock ? disembarkPoint.rotation : embarkRotation);
            if (controllerWasOn && rider.controller) rider.controller.enabled = true;
            if (dock) Agent.Rejoin(rider);
        }
        GardenUiInput.End(this);
    }

    private void OnDisable() => Disembark(false);
}
