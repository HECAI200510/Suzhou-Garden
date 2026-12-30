using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// Only change drawn vertices. Hit targets, navigation, safe-area layout and camera
// controls never change size when an icon is squeezed or springs back.
[DisallowMultipleComponent]
public sealed class GardenElasticInk : BaseMeshEffect
{
    Vector2 scale=Vector2.one;
    public void Paint(Vector2 s)
    {
        if(scale==s)return;
        scale=s;if(graphic)graphic.SetVerticesDirty();
    }
    public override void ModifyMesh(VertexHelper vh)
    {
        if(!IsActive() || scale==Vector2.one || vh.currentVertCount==0)return;
        Vector2 centre=graphic.rectTransform.rect.center;
        var p=UIVertex.simpleVert;
        for(int j=0;j<vh.currentVertCount;j++){
            vh.PopulateUIVertex(ref p,j);
            p.position.x=centre.x+(p.position.x-centre.x)*scale.x;
            p.position.y=centre.y+(p.position.y-centre.y)*scale.y;
            vh.SetUIVertex(p,j);
        }
    }
}

[DisallowMultipleComponent]
public sealed class GardenJellyMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler, ISubmitHandler
{
    Vector3 restScale;
    Vector2 value=Vector2.one,velocity;
    bool ready,hovered,selected,pressed,external;
    Selectable control;
    GardenElasticInk mark;
    RectTransform caption;
    Vector3 captionScale;
    int owner=int.MinValue;
    bool Allowed=>external || (control && control.IsInteractable());
    Vector2 Target=>pressed?new Vector2(1.054f,.89f):
        ((hovered||selected) && Allowed ? new Vector2(1.052f,1.032f):Vector2.one);
    public bool IsSettled=>(value-Target).sqrMagnitude<.000002f && velocity.sqrMagnitude<.0001f;
    void Awake()
    {
        restScale=transform.localScale;
        control=GetComponent<Selectable>();
        if(control && control.targetGraphic)Bind(control.targetGraphic);
        if(control && control is Button)
        {
            var child=transform.Find("Label") as RectTransform;
            if(child && child.GetComponent<TMPro.TMP_Text>()){caption=child;captionScale=child.localScale;}
        }
        ready=true;
    }
    void Bind(Graphic g)
    {
        mark=g.GetComponent<GardenElasticInk>();
        if(!mark)mark=g.gameObject.AddComponent<GardenElasticInk>();
    }
    public void SetCaption(RectTransform t){caption=t;captionScale=t.localScale;}
    public void BindTouch(Graphic g) { external=true; transform.localScale=restScale; Bind(g);value=Vector2.one;velocity=Vector2.zero; }
    public void Follow(bool down)
    {
        if(down==pressed)return;
        pressed=down;
        if(down) {value=new Vector2(1.03f,.935f);velocity=new Vector2(.38f,-1);Apply();}
        else Pulse();
    }
    void OnEnable(){if(ready && !external)Reveal();}
    void OnDisable()
    {
        hovered=selected=pressed=false;owner=int.MinValue;
        value=Vector2.one;velocity=Vector2.zero;
        if(ready)Apply();
    }
    public void Reveal()
    {
        if(!ready)return;
        value=mark?new Vector2(.923f,1.065f):new Vector2(.991f,.982f);
        velocity=mark?new Vector2(.75f,-.48f):new Vector2(.09f,.22f);Apply();
    }
    // 触发时沿用当前运动状态。改力度后应试一次快速连点，留意文字是否在回弹途中跳回原位。
    public void Pulse()
    {
        if(!isActiveAndEnabled)return;
        value=mark?new Vector2(.954f,1.104f):new Vector2(1.009f,.985f);
        velocity=mark?new Vector2(-.47f,.6f):Vector2.zero;Apply();
    }
    void LateUpdate()
    {
        if(!ready)return;
        if(!Allowed && (pressed||hovered||selected)){pressed=hovered=selected=false;owner=int.MinValue;}
        Vector2 goal=Target;
        if(velocity==Vector2.zero && value==goal)return;
        float left=Mathf.Min(.10f,Time.unscaledDeltaTime);
        while(left>0){
            float dt=Mathf.Min(left,.008f);
            velocity+=(goal-value)*(pressed?780:590)*dt;
            velocity*=Mathf.Exp(-(pressed?34:22)*dt);
            value+=velocity*dt;left-=dt;
        }
        if(IsSettled){value=goal;velocity=Vector2.zero;}
        Apply();
    }
    // 按钮外观与点击区域分开。题字只跟随约六成半的变形，细笔画在连续回弹时才不会被压扁。
    void Apply()
    {
        if(caption)caption.localScale=new Vector3(captionScale.x*(1+(value.x-1)*.65f),captionScale.y*(1+(value.y-1)*.65f),captionScale.z);
        if(mark){mark.Paint(value);return;}
        if(!control && !external)transform.localScale=new Vector3(restScale.x*value.x,restScale.y*value.y,restScale.z);
    }
    public void OnPointerEnter(PointerEventData e){if(Allowed && e.pointerId<0)hovered=true;}
    public void OnPointerExit(PointerEventData e){hovered=false;if(owner==e.pointerId){pressed=false;owner=int.MinValue;}}
    public void OnPointerDown(PointerEventData e)
    {
        if(!external && Allowed && e.button==PointerEventData.InputButton.Left && owner==int.MinValue){
            owner=e.pointerId; Follow(true);
        }
    }
    public void OnPointerUp(PointerEventData e)
    {
        if(owner!=e.pointerId)return;
        owner=int.MinValue;Follow(false);
    }
    public void OnSelect(BaseEventData e){if(Allowed && !(e is PointerEventData))selected=true;}
    public void OnDeselect(BaseEventData e){selected=false;}
    public void OnSubmit(BaseEventData e){if(Allowed)Pulse();}
}