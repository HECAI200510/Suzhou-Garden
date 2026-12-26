using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class GardenJellyMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler, ISubmitHandler
{
    private Vector3 restScale;
    private Vector2 value=Vector2.one,velocity;
    private bool ready,hovered,selected,pressed;
    private Selectable control;
    public bool IsSettled => (value-Target).sqrMagnitude<.00001f && velocity.sqrMagnitude<.0001f;
    private Vector2 Target => pressed?new Vector2(.94f,1.025f):((hovered || selected) && CanInteract?Vector2.one*1.025f:Vector2.one);
    private bool CanInteract => control && control.IsInteractable();
    private void Awake(){restScale=transform.localScale;control=GetComponent<Selectable>();ready=true;}
    private void OnEnable(){if(ready)Reveal();}
    private void OnDisable(){hovered=selected=pressed=false;value=Vector2.one;velocity=Vector2.zero;if(ready)transform.localScale=restScale;}
    public void Reveal(){if(!ready)return;value=new Vector2(.965f,.91f);velocity=new Vector2(-.12f,.7f);Apply();}
    public void Pulse(){if(!isActiveAndEnabled)return;value=new Vector2(1.06f,.955f);velocity=new Vector2(-.35f,.45f);Apply();}
    private void LateUpdate()
    {
        if(!ready)return;if(control && !control.IsInteractable())hovered=selected=pressed=false;
        if (velocity == Vector2.zero && value == Target) return;
        float remaining=Mathf.Min(Time.unscaledDeltaTime,.08f);
        while(remaining>0){float dt=Mathf.Min(remaining,.012f);velocity+=(Target-value)*240*dt;velocity*=Mathf.Exp(-20*dt);value+=velocity*dt;remaining-=dt;}
        if(IsSettled){value=Target;velocity=Vector2.zero;}Apply();
    }
    private void Apply(){transform.localScale=new Vector3(restScale.x*value.x,restScale.y*value.y,restScale.z);}
    public void OnPointerEnter(PointerEventData e){if(CanInteract)hovered=true;}
    public void OnPointerExit(PointerEventData e){hovered=pressed=false;}
    public void OnPointerDown(PointerEventData e){if(CanInteract && e.button==PointerEventData.InputButton.Left)pressed=true;}
    public void OnPointerUp(PointerEventData e){if(pressed){pressed=false;Pulse();}}
    public void OnSelect(BaseEventData e){if(CanInteract)selected=true;}
    public void OnDeselect(BaseEventData e){selected=pressed=false;}
    public void OnSubmit(BaseEventData e){if(CanInteract)Pulse();}
}
