using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// This layer has no raycaster. The existing UI continues to own focus, saves and input.
[DisallowMultipleComponent]
public sealed class GardenPortico : MonoBehaviour
{
    const string Name = "GardenPortico";
    [SerializeField] [Range(0,1)] float reflection = .74f;
    [SerializeField] [Range(0,1)] float petals = .82f;
    [SerializeField] [Range(.2f,1)] float departure = .34f;
    static GardenPortico active;
    static GameObject sheet;
    static Texture2D painting;
    static bool loading;
    static RawImage image;
    static CanvasGroup opacity;
    PorticoLight water;
    bool leaving;
    float phase;

    // Give the first presented frame a full-bleed background even while the
    // additive scene is joining. Only the sheet moves, never level0 or its camera.
    // 主场景一直保留世界和存档服务。门景用叠加加载，进园时只卸载这一层，避免重建整座园子。
    public static void Show()
    {
        if (active || loading) return;
        BuildSheet();
        if (Application.CanStreamedLevelBeLoaded(Name))
        {
            loading=true;
            var join=SceneManager.LoadSceneAsync(Name,LoadSceneMode.Additive);
            if(join!=null) return;
            loading=false;
        }
        var solo=SceneManager.CreateScene(Name);
        var root=new GameObject("Moon gate");
        SceneManager.MoveGameObjectToScene(root,solo);
        root.AddComponent<GardenPortico>();
    }

    static void BuildSheet()
    {
        if (sheet) return;
        var data = Resources.Load<TextAsset>("MoonGate");
        if(!data){Debug.LogError("Missing MoonGate");return;}
        painting = new Texture2D(2,2,TextureFormat.RGB24,false);
        painting.name = "Garden · evening";
        bool ok=painting.LoadImage(data.bytes,true);
        Resources.UnloadAsset(data);
        if(!ok){Destroy(painting); Debug.LogError("MoonGate JPEG"); return;}
        painting.wrapMode=TextureWrapMode.Clamp;
        painting.filterMode=FilterMode.Bilinear;
        sheet=new GameObject("月门 · 夕照",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup));
        var canvas=sheet.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder=-720;
        canvas.pixelPerfect=false;
        opacity=sheet.GetComponent<CanvasGroup>();
        opacity.blocksRaycasts=opacity.interactable=false;
        image=Child<RawImage>(sheet.transform,"画心");
        image.texture=painting; Fit();
    }
    static T Child<T>(Transform parent,string label) where T : Graphic
    {
        var go=new GameObject(label,typeof(RectTransform),typeof(CanvasRenderer));
        go.transform.SetParent(parent,false);
        var rect=(RectTransform)go.transform;
        rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
        rect.offsetMin=rect.offsetMax=Vector2.zero;
        var layer=go.AddComponent<T>();layer.raycastTarget=false;return layer;
    }
    // 屏幕宽高比变化时重算纸幅。月门与题字必须使用同一套参考尺寸，超宽屏也要检查按钮是否仍对得上。
    static void Fit()
    {
        if(!image || !painting || Screen.width<1 || Screen.height<1)return;
        var frame=image.rectTransform.rect;
        if(frame.height<1 || frame.width<1)return;
        float ratio=frame.width/frame.height*painting.height/painting.width;
        // Leave a margin on either side of the circle on a 4:3 tablet.
        float w=Mathf.Min(ratio,1), h=Mathf.Min(1,1/ratio);
        var rect=new Rect((1-w)*.425f,(1-h)*.50f,w,h);
        if(image.uvRect!=rect)image.uvRect=rect;
    }
    void Start()
    {
        if(active && active!=this){Destroy(gameObject);return;}
        active=this;loading=false;BuildSheet();
        if(!sheet)return;
        SceneManager.MoveGameObjectToScene(sheet,gameObject.scene);
        water=Child<PorticoLight>(sheet.transform,"落英 · 波光");
        Debug.Log("[Portico] "+gameObject.scene.name+" "+painting.width+"x"+painting.height+" active="+SceneManager.GetActiveScene().name);
    }
    void LateUpdate()
    {
        if(!sheet || leaving)return;
        Fit();
        phase+=Mathf.Min(.05f,Time.unscaledDeltaTime);
        water.Animate(image.uvRect,phase,reflection,petals);
        if(!GardenUiInput.Playing)return;
        opacity.alpha=Mathf.MoveTowards(opacity.alpha,0,Time.unscaledDeltaTime/departure);
        if(opacity.alpha>.0001f)return;
        leaving=true;
        sheet.SetActive(false);
        if(SceneManager.GetActiveScene()!=gameObject.scene && gameObject.scene.isLoaded)
            SceneManager.UnloadSceneAsync(gameObject.scene);
    }
    // 门景的绘画由 JPEG 临时解码而来。场景卸载时同时释放纹理，避免回到菜单时又多留一张画。
    void OnDestroy()
    {
        if(active!=this)return;
        active=null;loading=false;
        if(painting)Destroy(painting);
        if(sheet)Destroy(sheet);
        sheet=null;painting=null;image=null;opacity=null;
    }
}

// A few independent reflected highlights and falling wisteria petals.
// Animate a small transparent mesh. No texture readback or distortion of the painting.
public sealed class PorticoLight : MaskableGraphic
{
    Rect crop;float t,shine,bloom;
    public void Animate(Rect window,float time,float sun,float flowers)
    {
        if(Mathf.Abs(time-t)<.029f && crop==window)return;
        crop=window;t=time;shine=sun;bloom=flowers;SetVerticesDirty();
    }
    Vector2 Coord(float x, float y)
    {
        var r=rectTransform.rect;
        return new Vector2(r.x+r.width*(x/1672-crop.x)/crop.width,r.y+r.height*(1-y/941-crop.y)/crop.height);
    }
    void Fleck(VertexHelper v,float x,float y,float w,float h,float angle,Color color)
    {
        var p=Coord(x,y);float k=rectTransform.rect.width/(1672*crop.width);
        var l=k*w*new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
        var s=k*h*new Vector2(-Mathf.Sin(angle),Mathf.Cos(angle));
        int i=v.currentVertCount;
        v.AddVert(p-l,color,Vector2.zero);v.AddVert(p+s,color,Vector2.zero);
        v.AddVert(p+l,color,Vector2.zero);v.AddVert(p-s,color,Vector2.zero);
        v.AddTriangle(i,i+1,i+2);v.AddTriangle(i+2,i+3,i);
    }
    protected override void OnPopulateMesh(VertexHelper v)
    {
        v.Clear();
        if(crop.width<.01f || crop.height<.01f)return;
        for(int i=0;i<38;i++)
        {
            float wave=.5f+.5f*Mathf.Sin(t*(1.23f+.16f*(i%6))+2.2f*i);
            float x=455+Mathf.Sin(i*115.1f)*((i%4==0)?137:44)+Mathf.Sin(t*.6f+i)*5;
            Fleck(v,x,611+(i*79)%127,3+wave*(5+i%9),.62f+wave*.72f,.025f,
                new Color(1,.966f,.715f,shine*wave*wave*.78f));
        }
        for(int i=0;i<10;i++)
        {
            float life=Mathf.Repeat(.171f*i+t/(9f+i%4),1);
            float t1=life*11+i*3.65f;
            float x=265+i*12+52*life+19*Mathf.Sin(t1)+life*life*48;
            float y=123+life*(442+18*(i%5))+6*Mathf.Sin(t1*1.7f);
            float a=Mathf.Clamp01(Mathf.Min(life,1-life)*6)*bloom;
            float size=1.9f+.29f*(i%6);
            Fleck(v,x,y,size,1.4f+.82f*Mathf.Cos(2*t1),t1*.94f,new Color(.72f,.57f,.64f,.79f*a));
            Fleck(v,x+.74f,y-.64f,.82f*size,1,.94f*t1,new Color(1,.892f,.881f,a));
        }
    }
}
