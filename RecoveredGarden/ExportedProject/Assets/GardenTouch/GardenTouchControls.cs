#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Provide legacy-input-shaped values, not direct access to puzzle or save state.
// Only selected gameplay scripts alias Input to this class in a touch build.
public static class GardenTouchInput
{
    public static bool GetKeyDown(KeyCode key) => UnityEngine.Input.GetKeyDown(key)
        || Garden.Mobile.GardenTouchControls.Edge(key);
    public static bool GetKey(KeyCode key) => UnityEngine.Input.GetKey(key)
        || Garden.Mobile.GardenTouchControls.Held(key);
    public static float GetAxisRaw(string axis)
    {
        float hardware=UnityEngine.Input.GetAxisRaw(axis);
        if(Mathf.Abs(hardware)>.001f)return hardware;
        var move=Garden.Mobile.GardenTouchControls.Move;
        return axis=="Horizontal"?move.x:axis=="Vertical"?move.y:0;
    }
    public static float GetAxis(string axis)
    {
        var look=Garden.Mobile.GardenTouchControls.Look;
        switch(axis)
        {
            case "Mouse X":return look.x;
            case "Mouse Y":return look.y;
            case "Mouse ScrollWheel":return Garden.Mobile.GardenTouchControls.Zoom + UnityEngine.Input.mouseScrollDelta.y*.1f;
            default:return UnityEngine.Input.GetAxis(axis);
        }
    }
    public static Vector2 mouseScrollDelta => UnityEngine.Input.mouseScrollDelta;
    public static Vector3 mousePosition => Garden.Mobile.GardenTouchControls.Cloth;
    public static bool GetMouseButton(int i) => i==0 && Garden.Mobile.GardenTouchControls.Wiping;
    public static bool GetMouseButtonDown(int i) => i==0 && Garden.Mobile.GardenTouchControls.Shutter;
    public static string Prompt(string value)
    {
        if(string.IsNullOrEmpty(value))return value;
        if(value=="B 交谈    I 行囊")return "点气泡交谈";
        if(value.StartsWith("E ",StringComparison.Ordinal) || value.StartsWith("T ",StringComparison.Ordinal))
            value=value.Substring(2);
        if(value.IndexOf("· ",StringComparison.Ordinal)<0)return value;
        return value.Replace("· E ","· ").Replace("· T ","· ");
    }
}

namespace Garden.Mobile
{
    [DefaultExecutionOrder(-9100)]
    [DisallowMultipleComponent]
    public sealed class GardenTouchControls : MonoBehaviour
    {
        // Tap and hold actions are deliberately separate. A shutter requires a
        // release inside its own touch target, so a swipe can never take a picture.
        enum Page { None, Walk, Photo, Rotate, Wipe, Boat, Dialogue, Film, Book }
        enum Capture { Button, Stick, Pan, Pinch, Cloth }
        struct Finger
        {
            internal bool active;
            internal int id;
            internal Capture capture;
            internal Mark mark;
            internal Vector2 point;
        }
        struct Cell
        {
            internal GardenTouchMark icon;
            internal GardenJellyMotion feedback;
            internal Vector2 centre;
            internal float radius;
            internal bool button,shown;
        }
        readonly Cell[] cells=new Cell[Enum.GetValues(typeof(Mark)).Length];
        readonly Finger[] fingers=new Finger[10];
        readonly HashSet<KeyCode> edge=new HashSet<KeyCode>();
        readonly HashSet<KeyCode> held=new HashSet<KeyCode>();
        static GardenTouchControls instance;
        public static Vector2 Move { get; private set; }
        public static Vector2 Look { get; private set; }
        public static float Zoom { get; private set; }
        public static Vector3 Cloth { get; private set; }
        public static bool Wiping { get; private set; }
        public static bool Shutter { get; private set; }
        public static bool Edge(KeyCode k) => instance && instance.edge.Contains(k);
        public static bool Held(KeyCode k) => instance && instance.held.Contains(k);
        Page page;
        float scale,width,height;
        Rect bounds;
        bool crouch,menuAfterResume,closedForBackground;
        Vector2 stickOrigin,stickHead;
        int stick=-1,pan=-1,pinch=-1,cloth=-1;
        static readonly string[] ReaderNames =
        {
            "","移动摇杆","方向","靠岸","影册","行囊","切换兴盛和衰败","取景","操作指南","暂停","蹲行","跳跃",
            "互动","交谈","拍照","返回","上升","下降","向左旋转","向右旋转","上一部件","下一部件","翻开",
            "上一项","下一项","转向","缩放","擦拭","保存"
        };
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Enable()
        {
            SceneManager.sceneLoaded-=OnScene;
            SceneManager.sceneLoaded+=OnScene;
        }
        static void OnScene(Scene scene,LoadSceneMode mode)
        {
            if(scene.path!="Assets/Scenes/level0.unity")return;
            var host=new GameObject("游园 · 触控",typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(host,scene);
            host.AddComponent<GardenTouchControls>();
        }
        void Awake()
        {
            instance=this;
            Input.multiTouchEnabled=true;
            var canvas=gameObject.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=360;
            gameObject.AddComponent<GraphicRaycaster>();
            for(int i=1;i<cells.Length;i++)
            {
                var r=GardenPaper.Rect(transform, ReaderNames[i],0,0,0,0);
                r.anchorMin=r.anchorMax=Vector2.zero;
                cells[i].icon=r.gameObject.AddComponent<GardenTouchMark>();
                r.gameObject.SetActive(false);
            }
            Canvas.preWillRenderCanvases+=Present;
            ReadBounds();
            ResetPointers();
        }
        void OnDisable()
        {
            Canvas.preWillRenderCanvases-=Present;
            if(GardenUiInput.OwnedBy(this))GardenUiInput.End(this);
            ResetPointers();
            if(instance==this)instance=null;
        }
        void OnApplicationPause(bool paused)
        {
            if(paused){ ResetPointers(); menuAfterResume=GardenUiInput.CanExplore; }
            closedForBackground=paused;
        }
        void OnApplicationFocus(bool focused)
        {
            if(!focused)ResetPointers();
        }

        Page Current()
        {
            if(closedForBackground || GardenScrollView.BlocksInput || !GardenUiInput.Playing || GardenApiSettingsPanel.IsOpen)return Page.None;
            var owner=GardenUiInput.TouchOwner;
            if(owner)
            {
                if(owner is RotateMiniGameManager)return Page.Rotate;
                if(owner is VideoReadInteract read)return read.TouchBook?Page.Book:Page.Film;
                if(owner is WipeMiniGameUI)return Page.Wipe;
                if(owner is BoatTimelineInteract)return Page.Boat;
                if(owner is Maomao)return Page.Dialogue;
                return Page.None;
            }
            if(!GardenUiInput.WorldVisible)return Page.None;
            return GardenUiInput.Exploring?Page.Walk:Page.Photo;
        }
        void ClearSample()
        {
            edge.Clear();held.Clear();
            Move=Look=Vector2.zero;
            Zoom=0;Shutter=Wiping=false;
        }
        void ResetPointers()
        {
            ClearSample();
            Array.Clear(fingers,0,fingers.Length);
            stick=pan=pinch=cloth=-1;
            stickOrigin=new Vector2(206,189);
            stickHead=stickOrigin;
        }
        void ReadBounds()
        {
            var r=Screen.safeArea;
            if(r.width<100 || r.height<100)r=new Rect(0,0,Screen.width,Screen.height);
            if(r==bounds && scale>0)return;
            bounds=r;
            scale=Mathf.Max(.01f,Mathf.Min(bounds.width/1600f,bounds.height/900f));
            width=bounds.width/scale;height=bounds.height/scale;
            ResetPointers();
        }
        void SyncPage()
        {
            var next=Current();
            if(next==page)return;
            if(next!=Page.Walk && !GardenScrollView.IsOpen)crouch=false;
            ResetPointers();page=next;
        }
        void Update()
        {
            ReadBounds();SyncPage();ClearSample();
            if(page==Page.None)return;
            if(menuAfterResume && !closedForBackground)
            {
                menuAfterResume=false;
                if(GardenUiInput.CanExplore){edge.Add(KeyCode.Escape);return;}
            }
            if(page==Page.Walk && GardenScrollView.HelpKey && GardenScrollView.Open())
            {
                SyncPage();return;
            }
            Draw();
            var count=Input.touchCount;
            for(int i=0;i<count;i++)
            {
                var f=Input.GetTouch(i);
                Process(f.fingerId,f.phase,f.position);
                if(GardenScrollView.BlocksInput)return;
            }
#if UNITY_EDITOR || GARDEN_TOUCH_TEST
            if(count==0)
            {
                if(Input.GetMouseButtonDown(0))Process(-2,TouchPhase.Began,Input.mousePosition);
                else if(Input.GetMouseButtonUp(0))Process(-2,TouchPhase.Ended,Input.mousePosition);
                else if(Input.GetMouseButton(0))Process(-2,TouchPhase.Moved,Input.mousePosition);
            }
#endif
            if(crouch && page==Page.Walk)held.Add(KeyCode.Z);
            if(stick!=-1)
            {
                Vector2 diff=stickHead-stickOrigin;
                float force=diff.magnitude;
                Move=diff.normalized*Mathf.Clamp01((force-10f)/68f);
                if(force>84 && page==Page.Walk)held.Add(KeyCode.LeftShift);
            }
        }
        void Present()
        {
            if(!this || !isActiveAndEnabled)return;
            // Refresh before drawing so modal transitions never retain a stale joystick.
            SyncPage();Draw();
        }
        int FindFinger(int id)
        {
            for(int i=0;i<fingers.Length;i++)
                if(fingers[i].active && fingers[i].id==id)return i;
            return -1;
        }
        int Free()
        {
            for(int i=0;i<fingers.Length;i++)if(!fingers[i].active)return i;
            return -1;
        }
        bool Pressed(Mark m)
        {
            for(int i=0;i<fingers.Length;i++)
                if(fingers[i].active && fingers[i].mark==m)return true;
            return false;
        }
        void Process(int id,TouchPhase phase,Vector2 pixel)
        {
            var pos=(pixel-bounds.min)/scale;
            int slot=FindFinger(id);
            if(phase==TouchPhase.Began)
            {
                if(slot>=0 || !bounds.Contains(pixel))return;
                slot=Free();if(slot<0)return;
                var f=new Finger{active=true,id=id,point=pos};
                // Only the first touch in a target can own it.
                for(int i=1;i<cells.Length;i++)
                {
                    var c=cells[i];
                    if(c.shown && c.button && (pos-c.centre).sqrMagnitude<=c.radius*c.radius)
                    {
                        if(Pressed((Mark)i))return;
                        f.capture=Capture.Button;f.mark=(Mark)i;
                        fingers[slot]=f;Hold(f.mark);return;
                    }
                }
                if(page==Page.Wipe && cloth==-1){cloth=id;f.capture=Capture.Cloth;Cloth=pixel;Wiping=true;}
                else if(page==Page.Walk || page==Page.Photo)
                {
                    if(pos.x<width*.42f && pos.y<height*.61f && stick==-1)
                    {
                        stick=id;f.capture=Capture.Stick;
                        if((pos-stickOrigin).magnitude>145f)stickOrigin=new Vector2(Mathf.Clamp(pos.x,129,width*.5f-383),Mathf.Clamp(pos.y,132,height*.61f));
                        stickHead=pos;
                    }
                    else if(pan==-1){pan=id;f.capture=Capture.Pan;}
                    else if(pinch==-1 && page==Page.Walk){pinch=id;f.capture=Capture.Pinch;}
                    else return;
                }
                else return;
                fingers[slot]=f;return;
            }
            if(slot<0)return;
            var finger=fingers[slot];
            if(phase==TouchPhase.Ended || phase==TouchPhase.Canceled)
            {
                fingers[slot].active=false;
                switch(finger.capture)
                {
                    case Capture.Button:
                        var c=cells[(int)finger.mark];
                        if(c.shown && c.button && phase==TouchPhase.Ended && (pos-c.centre).magnitude<c.radius*1.21f)
                            Tap(finger.mark);
                        break;
                    case Capture.Stick:stick=-1;stickOrigin=new Vector2(206,189);stickHead=stickOrigin;break;
                    case Capture.Pan:pan=-1;break;
                    case Capture.Pinch:pinch=-1;break;
                    case Capture.Cloth:cloth=-1;break;
                }
                return;
            }
            switch(finger.capture)
            {
                case Capture.Button:
                    var c=cells[(int)finger.mark];
                    if(c.button && c.shown && (pos-c.centre).magnitude<c.radius*1.45f)Hold(finger.mark);
                    break;
                case Capture.Stick:stickHead=pos;break;
                case Capture.Pan:case Capture.Pinch:
                    int other=FindFinger(id==pan?pinch:pan);
                    if(other>=0)
                    {
                        Vector2 mate=fingers[other].point;
                        Zoom+=((pos-mate).magnitude-(finger.point-mate).magnitude)*.006f;
                    }
                    else if(id==pan)
                    {
                        Vector2 drag=Vector2.ClampMagnitude(pos-finger.point,248f);
                        Look+=drag*(page==Page.Photo?.040f:.048f);
                    }
                    break;
                case Capture.Cloth:Cloth=pixel;Wiping=true;break;
            }
            fingers[slot].point=pos;
        }
        void Hold(Mark m)
        {
            if(m==Mark.TurnLeft)held.Add(KeyCode.A);
            if(m==Mark.TurnRight)held.Add(KeyCode.D);
            if(m==Mark.Raise)held.Add(KeyCode.E);
            if(m==Mark.Lower)held.Add(KeyCode.Q);
        }
        void Tap(Mark m)
        {
            // A second simultaneous release cannot open a second owner in this frame.
            if(edge.Count>0 || Shutter)return;
            switch(m)
            {
                case Mark.Season:edge.Add(KeyCode.T);break;
                case Mark.Lens:edge.Add(KeyCode.R);break;
                case Mark.Bag:edge.Add(KeyCode.I);break;
                case Mark.Album:edge.Add(KeyCode.Tab);break;
                case Mark.Talk:edge.Add(KeyCode.B);break;
                case Mark.Act:edge.Add(KeyCode.E);break;
                case Mark.Shutter:Shutter=true;break;
                case Mark.Crouch:crouch=!crouch;break;
                case Mark.Leaf:case Mark.Jump:edge.Add(KeyCode.Space);break;
                case Mark.Up:edge.Add(KeyCode.W);break;
                case Mark.Down:edge.Add(KeyCode.S);break;
                case Mark.Pause:case Mark.Sail:case Mark.Back:
                    edge.Add(KeyCode.Escape);
                    break;
                case Mark.Guide:
                    if(page==Page.Walk && GardenScrollView.Open())SyncPage();
                    break;
            }
        }
        void CellAt(Mark m,Vector2 centre,float diameter,bool button=true,bool accent=false,bool dim=false)
        {
            int i=(int)m;
            var c=cells[i];
            c.shown=true;c.button=button;
            c.radius=diameter*.51f;
            c.centre=centre;
            var icon=c.icon;
            if(!icon.gameObject.activeSelf)icon.gameObject.SetActive(true);
            var rect=icon.rectTransform;
            Vector2 size=Vector2.one*(diameter*scale);
            Vector2 spot=bounds.min+centre*scale;
            if(rect.sizeDelta!=size)rect.sizeDelta=size;
            if(rect.anchoredPosition!=spot)rect.anchoredPosition=spot;
            if(icon.raycastTarget!=button)icon.raycastTarget=button;
            bool pressed=button && Pressed(m) || (m==Mark.Base || m==Mark.Thumb) && stick!=-1;
            if(button && m!=Mark.Base && m!=Mark.Thumb)
            {
                if(!c.feedback)
                {
                    c.feedback=GardenUiMotion.Attach(icon.gameObject);
                    if(c.feedback)c.feedback.BindTouch(icon);
                }
                if(c.feedback)c.feedback.Follow(pressed);
            }
            icon.Paint(m,ReaderNames[i],pressed,accent,dim);
            cells[i]=c;
        }
        void Place(Mark m,float x,float y,float diameter=100,bool accent=false,bool dim=false)
        {
            CellAt(m,new Vector2(x<0?width+x:x,y<0?height+y:y),diameter,true,accent,dim);
        }
        void Draw()
        {
            for(int i=1;i<cells.Length;i++)cells[i].shown=false;
            if(page==Page.Walk || page==Page.Photo)
            {
                CellAt(Mark.Base,stickOrigin,288,false);
                CellAt(Mark.Thumb,stickOrigin+Vector2.ClampMagnitude(stickHead-stickOrigin,91),98,false);
                if(page==Page.Walk)
                {
                    bool alive=TimeManager.Instance && TimeManager.Instance.CurrentState==TimeManager.TimeState.Prosperity;
                    Place(Mark.Season,84,-76,110,alive);
                    Place(Mark.Lens,207,-76,108);
                    Place(Mark.Bag,325,-76);
                    Place(Mark.Album,439,-76);
                    Place(Mark.Pause,-194,-76);
                    Place(Mark.Crouch,-333,114,105,crouch);
                    Place(Mark.Jump,-112,322,114);
                    bool ready=Move3D.Active && Move3D.Active.CurrentAction!=null && GardenUiInput.CanExplore;
                    Place(Mark.Act,-165,158,165,ready,!ready);
                    if(Maomao.IsPlayerNearAnyRobot)Place(Mark.Talk,-284,290,115);
                }
                else
                {
                    Place(Mark.Back,-80,-76);
                    Place(Mark.Album,84,-76);
                    Place(Mark.Raise,-322,272,115);
                    Place(Mark.Lower,-322,127,115);
                    Place(Mark.Shutter,-147,187,166,true);
                }
            }
            else if(page==Page.Rotate)
            {
                Place(Mark.Back,-80,-76);
                Place(Mark.TurnLeft,155,137,145);
                Place(Mark.TurnRight,-155,137,145);
                var dial=RotateMiniGameManager.Instance;
                if(dial && dial.TouchSelect){Place(Mark.Up,-145,466,105);Place(Mark.Down,-145,330,105);}
            }
            else if(page==Page.Boat)Place(Mark.Sail,-105,-96,117);
            else if(page==Page.Wipe || page==Page.Dialogue || page==Page.Film || page==Page.Book)
            {
                if(page==Page.Film)Place(Mark.Leaf,-125,125,128,true);
                // Keep the conversation settings button in the upper right accessible.
                if(page==Page.Dialogue)Place(Mark.Back,80,-76);else Place(Mark.Back,-80,-76);
            }
            // The existing question mark opens the shared sheet. Its own close control returns here.
            if(page==Page.Walk)Place(Mark.Guide,-80,-76,100);
            for(int i=1;i<cells.Length;i++)
                if(!cells[i].shown && cells[i].icon.gameObject.activeSelf)cells[i].icon.gameObject.SetActive(false);
        }
    }
}
#endif
