using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

[InitializeOnLoad]
public static class GardenArtPreview
{
    private const string Active="GardenArtPreview.Active",Stage="GardenArtPreview.Stage",Due="GardenArtPreview.Due";
    private static readonly List<string> errors=new List<string>(),warnings=new List<string>();
    [Serializable] public class Report {public int essayLength, displayedCharacters, longestControls, samples; public bool essayComplete, menu,wallVisibleAtStart,wallHiddenInPast,wallReturnsInPresent,wrongPhotoIgnored,repairCompleted,apiPanel,keyMasked,inputLocked,inputRestored,shotRecorded,albumOpened,dialogueOpened;public string[] errors,knownWarnings,shaderErrors;}
    private static Report report=new Report();
    private static readonly List<string> checks=new List<string>();
    private static GameObject complete;
    private static readonly string[] tutorial={GardenTutorialHud.PagePreference,GardenTutorialHud.CollapsedPreference};
    static GardenArtPreview()
    {
        EditorApplication.playModeStateChanged+=OnMode;
        EditorApplication.update+=Tick;
        Application.logMessageReceived+=OnLog;
    }
    private static string Output(string name) {var path=GardenRepairTools.Evidence("art-pass-preview/"+name);Directory.CreateDirectory(Path.GetDirectoryName(path));return path;}
    private static void OnLog(string message,string trace,LogType type)
    {
        if(!SessionState.GetBool(Active,false) || !EditorApplication.isPlaying) return;
        if(message.Contains("Failed to create agent") || message.Contains("Convex Mesh")) {if(!warnings.Contains(message))warnings.Add(message);return;}
        if((type==LogType.Error || type==LogType.Exception || type==LogType.Assert) && errors.Count<20) errors.Add(message);
    }

    [MenuItem("Garden/Preview garden and album")]
    public static void Begin()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (Application.isBatchMode)
            Debug.Log("GARDEN_VS_DEFAULT "+Unity.CodeEditor.CodeEditor.CurrentEditor.GetType().FullName+" "+
                (Unity.CodeEditor.CodeEditor.CurrentEditorInstallation ?? "").EndsWith("devenv.exe",StringComparison.OrdinalIgnoreCase));
        EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        SessionState.SetBool(Active,true);
        foreach(var k in tutorial) SessionState.SetInt(Active+k,PlayerPrefs.GetInt(k,-1));
        Next(0,2);
        EditorApplication.isPlaying=true;
    }
    private static void OnMode(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Active,false)) return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {
            ShaderUtil.allowAsyncCompilation=false;
            Application.runInBackground=true;
            report=new Report();
            errors.Clear(); warnings.Clear(); checks.Clear();
            if (Units(new string('字',21))<=20 || Units("W A S D   走")!=5) errors.Add("Control counter failed");
            Next(0,3);
        }
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Active,false);
            foreach(var k in tutorial)
            {
                int v=SessionState.GetInt(Active+k,-1);
                if(v<0) PlayerPrefs.DeleteKey(k); else PlayerPrefs.SetInt(k,v);
            }
            PlayerPrefs.Save();
            if(Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt("GardenArtPreview.Exit",2));
        }
    }
    private static int earliest;
    private static void Next(int stage,float seconds)
    {
        SessionState.SetInt(Stage,stage);
        SessionState.SetFloat(Due,(float)EditorApplication.timeSinceStartup+seconds);
        earliest=Time.frameCount+2;
    }
    public static void Capture(Camera camera,string file,int width=1920,int height=1080)
    {
        var overlays=UnityEngine.Object.FindObjectsOfType<Canvas>().Where(c=>c.isRootCanvas && c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
        var cameras=overlays.Select(c=>c.worldCamera).ToArray();var distances=overlays.Select(c=>c.planeDistance).ToArray();
        var scalers=overlays.Select(c=>c.GetComponent<CanvasScaler>()).ToArray();var enabled=scalers.Select(s=>s && s.enabled).ToArray();var factors=overlays.Select(c=>c.scaleFactor).ToArray();
        var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);target.Create();
        var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;var oldAspect=camera.aspect;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false);
        try {
            camera.targetTexture=target;camera.aspect=(float)width/height;
            for(int i=0;i<overlays.Length;i++){
                if(scalers[i]) {scalers[i].enabled=false;var reference=scalers[i].referenceResolution;overlays[i].scaleFactor=scalers[i].screenMatchMode==CanvasScaler.ScreenMatchMode.Expand ? Mathf.Min(width/reference.x,height/reference.y) : Mathf.Pow(2,Mathf.Lerp(Mathf.Log(width/reference.x,2),Mathf.Log(height/reference.y,2),scalers[i].matchWidthOrHeight));}
                overlays[i].renderMode=RenderMode.ScreenSpaceCamera;overlays[i].worldCamera=camera;
                // Overlay UI normally ignores world depth. Keep this diagnostic camera-plane
                // conversion just beyond the near clip so the player cannot occlude the UI.
                overlays[i].planeDistance=camera.nearClipPlane+.065f;
            }
            Canvas.ForceUpdateCanvases();
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};
            RenderPipeline.SubmitRenderRequest(camera,request);
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
            if (file.StartsWith("01-menu"))
            {
                var title=UnityEngine.Object.FindObjectOfType<StartPanel>().transform.Find("Title/Image") as RectTransform;
                var corners=new Vector3[4]; title.GetWorldCorners(corners);
                if(corners.Select(v=>camera.WorldToViewportPoint(v)).Any(v=>v.x<0 || v.x>1 || v.y<0 ||v.y>1))
                    errors.Add("Clipped title in "+file);
            }
            CheckText(file);
            RenderTexture.active=target;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(Output(file),image.EncodeToPNG());
        } finally {
            for(int i=0;i<overlays.Length;i++){overlays[i].renderMode=RenderMode.ScreenSpaceOverlay;overlays[i].worldCamera=cameras[i];overlays[i].planeDistance=distances[i];overlays[i].scaleFactor=factors[i];if(scalers[i])scalers[i].enabled=enabled[i];}
            camera.targetTexture=oldTarget;camera.aspect=oldAspect;RenderTexture.active=oldActive;UnityEngine.Object.DestroyImmediate(image);target.Release();UnityEngine.Object.DestroyImmediate(target);
        }
    }

    // Record counts only. Never log player inputs or provider data.
    private static int Units(string text)
    {
        int n=0;
        for(int i=0;i<(text??"").Length;i++)
            if(!char.IsWhiteSpace(text[i]) && text[i]!='\u200B' && !char.IsLowSurrogate(text[i])) n++;
        return n;
    }

    private static void CheckText(string file)
    {
        if(!SessionState.GetBool(Active,false) || file.StartsWith("../")) return;
        var npc=UnityEngine.Object.FindObjectOfType<Maomao>();
        int story=0;
        // The initial four menu choices are baked into the original button sprites.
        int n=file.Contains("-menu")?8:0;
        bool config=GardenApiSettingsPanel.IsOpen;
        foreach (var g in UnityEngine.Object.FindObjectsOfType<Graphic>())
        {
            if(!g.isActiveAndEnabled || !g.canvas || !g.canvas.enabled || g.color.a<.01f ||
                g.canvasRenderer.GetInheritedAlpha()<.01f) continue;
            if(config && !g.GetComponentInParent<GardenApiSettingsPanel>())continue;
            string value;
            if(g is Text legacy)value=legacy.text;
            else if (g is TMP_Text t)value=t.text;
            else continue;
            if(g.name=="Garden essay" || (npc && g==npc.npcText)){story+=Units(value);continue;}
            var field=g.GetComponentInParent<TMP_InputField>();
            if(field && g==field.textComponent)continue;
            n+=Units(value);
        }
        report.longestControls=Math.Max(report.longestControls,n);
        report.samples++;
        checks.Add(file+"   controls="+n+"   narrative="+story);
        if(n>20)errors.Add("Controls "+n+" in "+file);
    }

    private static readonly Vector3 WallEye=new Vector3(2.4f,1.35f,10.10f);
    private static readonly Vector3 WallAim=new Vector3(2.37f,.82f,7.93f);
    private static void WallCapture(string file)
    {
        var cam=Camera.main;
        var p=cam.transform.position;
        var q=cam.transform.rotation;
        try
        {
            cam.transform.position=WallEye;
            cam.transform.LookAt(WallAim);
            Capture(cam,file);
        }
        finally {cam.transform.SetPositionAndRotation(p,q);}
    }

    private static void WatchText()
    {
        var lines=new List<string>();
        foreach(var label in UnityEngine.Object.FindObjectsOfType<TextMeshProUGUI>())
        {
            if(!label.font || !label.fontSharedMaterial || !label.canvas) continue;
            lines.Add(label.transform.parent.name+"/"+label.name+" | "+label.font.name+" | "+label.fontSharedMaterial.shader.name+
                " | "+label.textInfo.characterCount+" / "+label.textInfo.meshInfo[0].vertexCount+
                " atlas "+label.font.atlasTexture.width+"x"+label.font.atlasTexture.height+
                " | "+label.canvas.additionalShaderChannels+" | "+label.canvasRenderer.cull+" | "+label.color);
        }
        File.WriteAllLines(Output("type.txt"),lines);
    }
    private static void Tick()
    {
        if(!SessionState.GetBool(Active,false) || !EditorApplication.isPlaying ||
            Time.frameCount<earliest || EditorApplication.timeSinceStartup<SessionState.GetFloat(Due,float.MaxValue))return;
        int stage=SessionState.GetInt(Stage,0);
        try {
            var camera=UniversalCamera.Instance;
            var animation=UnityEngine.Object.FindObjectOfType<AlembicPhotoEventListener>(true);
            var npc=UnityEngine.Object.FindObjectOfType<Maomao>();
            var gallery=AlbumManager.Instance;
            Debug.Log("GARDEN_PREVIEW "+stage+" | "+(Move3D.Active ? Move3D.Active.transform.position.ToString() : "-")+
                " | "+GardenUiInput.CanExplore+" | "+Time.frameCount);
            switch(stage)
            {
                case 0:
                    var menu=UnityEngine.Object.FindObjectOfType<StartPanel>();
                    if(!menu) throw new Exception("Start panel unavailable");
                    if(menu.group.alpha<.99f && Time.time < 12) {Next(0,.5f);return;}
                    report.menu=menu.start;
                    report.wallVisibleAtStart=animation && animation.gameObject.activeInHierarchy &&
                        animation.abcPlayer.GetComponentsInChildren<Renderer>(true).Any(r=>r.enabled && !r.forceRenderingOff);
                    Capture(Camera.main,"01-menu.png");
                    Capture(Camera.main,"01-menu-4x3.png",1280,960);
                    Capture(Camera.main,"01-menu-wide.png",2100,900);
                    menu.extra.onClick.Invoke();
                    Next(23,.84f);break;
                case 23:
                    Capture(Camera.main,"01-extras.png");
                    UnityEngine.Object.FindObjectOfType<ExtraPanel>().quit.onClick.Invoke();
                    Next(24,.84f);break;
                case 24:
                    UnityEngine.Object.FindObjectOfType<StartPanel>().setting.onClick.Invoke();
                    Next(20,.85f);break;
                case 20:
                    Capture(Camera.main,"01-settings.png");
                    Capture(Camera.main,"01-settings-4x3.png",1280,960);
                    UnityEngine.Object.FindObjectOfType<SettingPanel>().quit.onClick.Invoke();
                    Next(21,.8f);break;
                case 21:
                    UnityEngine.Object.FindObjectOfType<StartPanel>().start.onClick.Invoke();
                    Next(1,1.6f);break;
                case 1:
                    Capture(Camera.main,"02-gameplay.png");
                    GardenTutorialHud.Instance.SetCollapsed(false);
                    GardenTutorialHud.Instance.SetPage(0);
                    Next(2,.3f);break;
                case 2:
                    Capture(Camera.main,"03-guide.png");WatchText();
                    for(int p=0;p<19;p++)
                    {
                        GardenTutorialHud.Instance.SetPage(p);
                        Canvas.ForceUpdateCanvases();
                        CheckText("guide "+(p+1));
                    }
                    GardenTutorialHud.Instance.SetPage(0);
                    GardenApiSettingsPanel.Open();
                    Next(3,.35f);break;
                case 3:
                    report.apiPanel=GardenApiSettingsPanel.IsOpen;
                    report.inputLocked=camera.isInputLocked && GardenApiSettingsPanel.BlockGameplayInput;
                    // No user-supplied text or credentials in review images.
                    foreach(var f in UnityEngine.Object.FindObjectsOfType<TMP_InputField>())
                    {
                        if (f.name=="API Key") report.keyMasked=f.contentType==TMP_InputField.ContentType.Password;
                        f.SetTextWithoutNotify(""); f.ForceLabelUpdate();
                    }
                    Next(4,.2f);break;
                case 4:
                    Capture(Camera.main,"04-configuration.png");
                    GardenApiSettingsPanel.Close();
                    report.inputRestored=!camera.isInputLocked && !GardenApiSettingsPanel.IsOpen;
                    Next(5,.4f);break;
                case 5:
                    if(npc && npc.IsPlayerNearby) npc.SendMessage("BeginConversation");
                    Next(6,2f);break;
                case 6:
                    report.dialogueOpened=npc && npc.dialoguePanel && npc.dialoguePanel.activeInHierarchy;
                    if(report.dialogueOpened)
                    {
                        Capture(Camera.main,"05-dialogue.png");
                        Capture(Camera.main,"05-dialogue-4x3.png",1280,960);
                        Capture(Camera.main,"05-dialogue-wide.png",2100,900);
                        npc.SendMessage("EndConversation");
                    }
                    Next(7,.4f);break;
                case 7:
                    WallCapture("06-broken-wall.png");
                    TimeManager.Instance.StartCoroutine("SwitchTimeRoutine");
                    Next(8,2f);break;
                case 8:
                    if(TimeManager.Instance.IsSwitching){Next(8,.3f);return;}
                    report.wallHiddenInPast=animation && !animation.gameObject.activeInHierarchy;
                    WallCapture("07-past-wall.png");
                    TimeManager.Instance.StartCoroutine("SwitchTimeRoutine");
                    Next(9,2f);break;
                case 9:
                    if(TimeManager.Instance.IsSwitching){Next(9,.3f);return;}
                    report.wallReturnsInPresent=animation && animation.gameObject.activeInHierarchy &&
                        animation.abcPlayer.GetComponentsInChildren<Renderer>(true).Any(r=>r.enabled && !r.forceRenderingOff);
                    float before=animation.abcPlayer.CurrentTime;
                    animation.SendMessage("HandlePhotoTaken","wrong-target");
                    report.wrongPhotoIgnored=animation.abcPlayer.CurrentTime==before;
                    complete=animation.obj;
                    Camera.main.transform.rotation=Quaternion.LookRotation(WallAim-WallEye);
                    camera.SendMessage("SwitchMode");
                    Next(10,1.4f);break;
                case 10:
                    if(camera.currentMode==UniversalCamera.CameraMode.Transition){Next(10,.2f);return;}
                    Camera.main.transform.position=WallEye;
                    Next(11,.35f);break;
                case 11:
                    Capture(Camera.main,"08-viewfinder.png");
                    UnityEngine.Object.FindObjectOfType<PhotoSystem>().TakePhoto();
                    Next(12,1.2f);break;
                case 12:
                    report.shotRecorded=gallery.savedPhotos.Any(p=>p.photoID=="zhaobi_full");
                    Capture(Camera.main,"09-result.png");
                    gallery.ToggleAlbum();
                    Next(13,.4f);break;
                case 13:
                    report.albumOpened=gallery.IsOpen;
                    Capture(Camera.main,"10-album.png");
                    if(gallery.IsOpen && gallery.savedPhotos.Count>0) gallery.ShowFullScreen(gallery.savedPhotos[0]);
                    Next(14,.4f);break;
                case 14:
                    Capture(Camera.main,"11-reading.png");
                    Capture(Camera.main,"11-reading-4x3.png",1280,960);
                    Capture(Camera.main,"11-reading-wide.png",2100,900);
                    if(gallery.IsOpen && gallery.savedPhotos.Count>0)
                    {
                        var essay=UnityEngine.Object.FindObjectsOfType<TMP_Text>().First(t=>t.name=="Garden essay");
                        var scroll=essay.GetComponentInParent<ScrollRect>();
                        report.essayLength=gallery.savedPhotos[0].annotation.Length;
                        report.displayedCharacters=essay.textInfo.characterCount;
                        report.essayComplete=essay.text==gallery.savedPhotos[0].annotation && !essay.isTextTruncated;
                        scroll.verticalNormalizedPosition=0;
                    }
                    Next(22,.45f);break;
                case 22:
                    Capture(Camera.main,"11-reading-end.png");
                    if (gallery.IsOpen)
                    {
                        var e=UnityEngine.Object.FindObjectsOfType<TMP_Text>().First(t=>t.name=="Garden essay");
                        var viewport=e.GetComponentInParent<ScrollRect>().viewport;
                        var c=e.textInfo.characterInfo.Take(e.textInfo.characterCount).Last(k=>k.isVisible);
                        var v=viewport.InverseTransformPoint(e.rectTransform.TransformPoint(c.bottomLeft));
                        report.essayComplete &= v.y>=viewport.rect.yMin-1 && v.y<=viewport.rect.yMax+1;
                        checks.Add("last character in viewport="+report.essayComplete);
                    }
                    if(gallery.IsOpen) gallery.ToggleAlbum();
                    Next(15,.4f);break;
                case 15:
                    if(camera.currentMode==UniversalCamera.CameraMode.Photo) camera.SendMessage("SwitchMode");
                    Next(16,1.2f);break;
                case 16:
                    if(AlembicPhotoEventListener.IsRepairing || camera.currentMode==UniversalCamera.CameraMode.Transition)
                    {Next(16,.75f);return;}
                    report.repairCompleted=!animation && complete && complete.activeSelf;
                    WallCapture("12-repaired-wall.png");
                    report.shaderErrors=new[]{Shader.Find("Garden/Grass Ground"),Shader.Find("Garden/UI White Outline"),Shader.Find("Garden/Weathered Screen Wall"),GardenPaper.Font.material.shader}
                        .Where(s=>s).SelectMany(s=>ShaderUtil.GetShaderMessages(s).Where(m=>m.severity.ToString()=="Error").Select(m=>m.message)).ToArray();
                    Finish();break;
            }
        } catch(Exception e){errors.Add("Step "+stage+" "+e);Finish();}
    }
    private static void Finish()
    {
        File.WriteAllLines(Output("controls.txt"),checks);
        report.errors=errors.ToArray();report.knownWarnings=warnings.ToArray();
        File.WriteAllText(Output("preview-report.json"),JsonUtility.ToJson(report,true));
        bool ok=report.menu && report.wallVisibleAtStart && report.wallHiddenInPast && report.wallReturnsInPresent &&
            report.essayComplete && report.wrongPhotoIgnored && report.repairCompleted && report.shotRecorded && report.albumOpened &&
            report.apiPanel && report.keyMasked && report.inputLocked && report.inputRestored &&
            report.errors.Length==0 && report.shaderErrors!=null && report.shaderErrors.Length==0;
        Debug.Log(ok?"GARDEN_ART_OK":"GARDEN_ART_FAILED");
        SessionState.SetInt("GardenArtPreview.Exit",ok?0:2);
        Next(99,999);EditorApplication.isPlaying=false;
    }
}
