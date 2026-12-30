using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class GardenObjects:MonoBehaviour {
 const string Folder="Implements/";
 [StructLayout(LayoutKind.Sequential)]
 struct Vertex {
  public Vector3 position,normal;
  public Vector2 uv;
 }
 static readonly VertexAttributeDescriptor[] Layout={
  new VertexAttributeDescriptor(VertexAttribute.Position),
  new VertexAttributeDescriptor(VertexAttribute.Normal),
  new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2)
 };
 static readonly string[] LodNames={"ivy","creeper","broom","tea","shears","lamp","stone","weave"};
 struct Shape {
  public TextAsset file;
  public Vector3 size;
  public int lodOffset;

 }
 readonly Dictionary<string,Shape> geometry=new Dictionary<string,Shape>(12);
 readonly Dictionary<string,Material> looks=new Dictionary<string,Material>(11);
 readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>(66);
 readonly List<(MeshRenderer src,MeshRenderer dst,MeshRenderer far)> pairs=new List<(MeshRenderer,MeshRenderer,MeshRenderer)>(14);
 TextAsset distance;
 Shader shader;
 static Quaternion Face(float angle) => Quaternion.Euler(0,angle,0);

 // Each optional LOD entry maps its vertices back to the original stream,
 // followed by compact 16-bit indices. A stale entry cannot replace the near mesh.
 int FarOffset(string id,int n,int q){
  if(!distance)distance=Resources.Load<TextAsset>(Folder+"distance");
  if(!distance)return 0;
  var data=distance.GetData<ushort>();
  if(data.Length<2||data[0]!=0xa310||data[1]!=LodNames.Length)return 0;
  int pos=2;
  for(int i=0;i<LodNames.Length;i++){
   if(pos+4>data.Length)return 0;
   int count=data[pos+2],indices=data[pos+3],end=pos+4+count+indices;
   if(count==0||indices==0||indices%3!=0||end>data.Length)return 0;
   if(LodNames[i]==id){
    if(n!=data[pos]||q!=data[pos+1]||data[pos+3+count]>=n)return 0;
    return pos;
   }
   pos=end;
  }
  return 0;
 }
 bool Read(string id,out Shape s){
  if(geometry.TryGetValue(id,out s))return true;
  var asset=Resources.Load<TextAsset>(Folder+id);
  if(!asset)return false;
  var raw=asset.GetData<int>();
  if(raw.Length<2)return false;
  int n=raw[0],q=raw[1];
  if(n<3||n>65535||q<3||q%3!=0||raw.Length-2-8*n!=q)return false;
  var data=raw.GetSubArray(2,n*8).Reinterpret<Vertex>(4);
  Vector3 lo=data[0].position,hi=lo;
  for(int k=1;k<n;k++){
   var p=data[k].position;
   lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);
  }
  s=new Shape{file=asset,size=hi-lo,lodOffset=FarOffset(id,n,q)};
  if(s.size.x<=0||s.size.y<=0||s.size.z<=0)return false;
  geometry.Add(id,s);
  return true;
 }
 // 从二进制流写顶点后要显式恢复包围盒。曾经出现网格有面却整片消失，原因是视锥拿到了零尺寸边界。
 Mesh CreateMesh<T>(string id,NativeArray<Vertex> data,NativeArray<T> indices) where T:struct{
  var mesh=new Mesh{name="Jiangnan | "+id};
  mesh.hideFlags=HideFlags.DontSave;
  mesh.SetVertexBufferParams(data.Length,Layout);
  mesh.SetVertexBufferData(data,0,0,data.Length);
  mesh.SetIndices(indices,MeshTopology.Triangles,0,true);
  mesh.RecalculateTangents();
  // The native buffer path can leave the mesh-wide bounds at the pivot,
  // even when SetIndices calculated a nonempty submesh. Bake the box before
  // releasing CPU data, otherwise off-axis props vanish during frustum culling.
  mesh.RecalculateBounds();
  var bounds=mesh.bounds;
  if(bounds.size.x<=0f || bounds.size.y<=0f || bounds.size.z<=0f){
   bounds=new Bounds(data[0].position,Vector3.zero);
   for(int i=1;i<data.Length;i++)bounds.Encapsulate(data[i].position);
   mesh.bounds=bounds;
  }
  mesh.UploadMeshData(true);
  return mesh;
 }
 void Bake(string id,Shape s,bool attached,Matrix4x4 local,out Mesh near,out Mesh far){

  var raw=s.file.GetData<int>();
  int n=raw[0],q=raw[1];
  var source=raw.GetSubArray(2,n*8).Reinterpret<Vertex>(4);
  var indices=raw.GetSubArray(2+n*8,q);
  // Leave the source TextAsset untouched. Perform the parent transform once,
  // before calculating tangents. Free temp buffers before processing the next prop.
  using(var tempVertices=new NativeArray<Vertex>(n,Allocator.Temp,NativeArrayOptions.UninitializedMemory)){
   var vertices=tempVertices;
   if(attached){
    var it=local.inverse.transpose;
    for(int k=0;k<n;k++){
     var v=source[k];
     v.position=local.MultiplyPoint3x4(v.position);
     v.normal=it.MultiplyVector(v.normal).normalized;
     vertices[k]=v;
    }
   }else vertices.CopyFrom(source);
   near=CreateMesh(id,vertices,indices);
   far=null;
   int offset=s.lodOffset;
   if(offset!=0){
    var lod=distance.GetData<ushort>();
    int count=lod[offset+2],idx=lod[offset+3];
    using(var tempReduced=new NativeArray<Vertex>(count,Allocator.Temp,NativeArrayOptions.UninitializedMemory)){
     var reduced=tempReduced;
     for(int k=0;k<count;k++)reduced[k]=vertices[lod[offset+4+k]];
     far=CreateMesh(id+" far",reduced,lod.GetSubArray(offset+4+count,idx));
    }
   }
  }

 }

 Material Finish(string id) {
  if(looks.TryGetValue(id,out var known))return known;
  if(!shader)shader=Resources.Load<Shader>(Folder+"Handwork");
  if(!shader || !shader.isSupported)return null;
  var mat=new Material(shader){name=id};owned.Add(mat);
  mat.SetTexture("_BaseMap",Resources.Load<Texture2D>(Folder+id+"_color"));
  mat.SetTexture("_Relief",Resources.Load<Texture2D>(Folder+id+"_normal"));
  mat.SetTexture("_Finish",Resources.Load<Texture2D>(Folder+id+"_properties"));
  if(id=="creeper"||id=="ivy"||id=="sprig"){
    mat.SetFloat("_Trans",.48f);mat.SetColor("_Tone",id=="creeper"?new Color(1.14f,1.32f,1.02f):Color.white);
  }
  if(id=="lamp"){ mat.SetFloat("_Lumen",.92f);mat.SetFloat("_Trans",.75f); }
  if(id=="stone")mat.SetFloat("_Lumen",.19f);
  looks[id]=mat;return mat;
 }
 static MeshRenderer Bind(GameObject go,Mesh mesh,Material mat){
  go.GetComponent<MeshFilter>().sharedMesh=mesh;
  var r=go.GetComponent<MeshRenderer>();
  r.localBounds=mesh.bounds;
  r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.TwoSided;
#if UNITY_EDITOR
  if(mesh.vertexCount>0){
   var size=r.localBounds.size;
   var world=r.bounds.size;
   bool live=r.gameObject.activeInHierarchy;
   bool ok=size.x>0f && size.y>0f && size.z>0f &&
           (!live || (world.x>0f && world.y>0f && world.z>0f));
   Debug.Log("G10_BOUNDS "+(ok?"OK ":"EMPTY ")+mesh.name+" parent="+
             go.transform.parent.name+" vertices="+mesh.vertexCount+" local="+
             size.ToString("F6")+" world="+world.ToString("F4")+" live="+live);
  }
#endif
  return r;
 }
 // 替换美术网格时沿用原交互根节点。剪藤和拾取都要能一次收走近景、远景两套模型，重进也不能复生。
 void Place(string id,MeshRenderer src,Vector3 p, Quaternion orient, Vector3 extents,bool replace=true) {
  int key=id=="weave" ? Routes.Length+2 : src ? slot : Routes.Length+(id=="lamp" ? 0 : 1);
  var cached=Reusable[key];
  bool available=cached.id==id && cached.near;
  Shape shape=default;
  if(!available && !Read(id,out shape))return;
  var mat=Finish(id=="weave" ? "ivy" : id);
  if(!mat)return;
  var go=new GameObject("器物 / "+id,typeof(MeshFilter),typeof(MeshRenderer));
  owned.Add(go);
  var t=go.transform;
  var b=available ? cached.size : shape.size;
  var scale=new Vector3(extents.x/b.x,extents.y/b.y,extents.z/b.z);
  var local=Matrix4x4.identity;
  if(src){
   t.SetParent(src.transform,false);
   go.layer=src.gameObject.layer;
   local=t.worldToLocalMatrix*Matrix4x4.TRS(p,orient,scale);
  }else{
   t.SetParent(transform,false);
   t.SetPositionAndRotation(p,orient);
   t.localScale=scale;
  }
  Mesh mesh,distant;
  if(available && cached.local.Equals(local)){
   mesh=cached.near;distant=cached.far;reused++;
  }else{
   if(available && !Read(id,out shape)){Destroy(go);return;}
   Bake(id,shape,src,local,out mesh,out distant);
   if(!cached.near){
    Reusable[key]=new Baked{id=id,local=local,size=shape.size,near=mesh,far=distant};
   }else{
    // An animated source can have a different transform on a later visit.
    // The replacement then belongs to this scene only.
    owned.Add(mesh);
    if(distant)owned.Add(distant);
   }
  }
  var r=Bind(go,mesh,mat);
  MeshRenderer far=null;
  if(distant){
   var child=new GameObject("远景",typeof(MeshFilter),typeof(MeshRenderer));
   child.transform.SetParent(t,false);child.layer=go.layer;
   far=Bind(child,distant,mat);
   var group=go.AddComponent<LODGroup>();
   // Keep the first arch unchanged. Approach the rear arch and eave before switching.
   float threshold=id=="ivy" ? (p.z < -98f ? .09f : .125f) :
                   (id=="creeper" || id=="weave") ? .125f : id=="lamp" ? .066f : .072f;
   group.SetLODs(new[]{new LOD(threshold,new Renderer[]{r}),new LOD(.0035f,new Renderer[]{far})});
   group.localReferencePoint=mesh.bounds.center;
   Vector3 s=t.lossyScale;
   float largest=Mathf.Max(Mathf.Abs(s.x),Mathf.Max(Mathf.Abs(s.y),Mathf.Abs(s.z)));
   group.size=Mathf.Max(extents.x,Mathf.Max(extents.y,extents.z))/Mathf.Max(.00001f,largest);
  }
  if(src&&replace){
   r.enabled=src.enabled;
   if(far)far.enabled=src.enabled;
   pairs.Add((src,r,far));src.forceRenderingOff=true;
  }
 }

 // Stable M13 source paths, including the spaces around the A-area name.
 // An absent pickup has no replacement. Never retain a scene object across reloads.
 static readonly (string root,string child)[] Routes={
  ("新场景"," A区：迎翠门庭（障景） /工具/道具模型/扫帚"),
  ("新场景"," A区：迎翠门庭（障景） /工具/道具模型/园艺剪"),
  ("新场景","B区：东廊画影（隔景）/石桌"),
  ("C区：藕香水榭（对景·东岸）","枯枝"),
  ("C区：藕香水榭（对景·东岸）","木舟/一支木船桨 (1)"),
  ("C区：藕香水榭（对景·东岸）","木舟/一支木船桨"),
  ("C区：藕香水榭（对景·东岸）","茶具1"),
  ("E→F衔接：门前密码盘","tengwan(easy).3 (1)"),
  ("E→F衔接：门前密码盘","tengwan(easy).3 (2)"),
  ("tengwan(easy).3",null),
  ("tengwan(easy).3 (1)",null),
  ("tengwan(easy).3 (2)",null),
  ("tengwan(easy).3 (3)",null),
  ("园艺剪 (1)",null),
  ("shuzhai(wanzheng) (1)","pCube6")
 };
 struct Baked {
  public string id;
  public Matrix4x4 local;
  public Vector3 size;
  public Mesh near,far;
 }
 // Cache the original routes, lamp, stone, and the front dial child separately.
 static readonly Baked[] Reusable=new Baked[Routes.Length+3];
 MeshRenderer broomDecoration;
 int slot,reused,routeCount;
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
 static void ResetSession(){
  ReleaseMeshes();
  UnityEngine.SceneManagement.SceneManager.sceneLoaded-=OnLoaded;
  UnityEngine.SceneManagement.SceneManager.sceneLoaded+=OnLoaded;
  Application.quitting-=ReleaseMeshes;
  Application.quitting+=ReleaseMeshes;
 }
 static void OnLoaded(UnityEngine.SceneManagement.Scene scene,UnityEngine.SceneManagement.LoadSceneMode mode){
  if(mode==UnityEngine.SceneManagement.LoadSceneMode.Single && scene.path!="Assets/Scenes/level0.unity")
   ReleaseMeshes();
 }
 static void ReleaseMeshes(){
  for(int i=0;i<Reusable.Length;i++){
   var pair=Reusable[i];
   if(pair.near)Destroy(pair.near);
   if(pair.far)Destroy(pair.far);
   Reusable[i]=default;
  }
 }
 void CollectSources(){
  var scene=gameObject.scene;
  var roots=new List<GameObject>(scene.rootCount+1);
  scene.GetRootGameObjects(roots);
  foreach(var root in roots){
   if(!root)continue;
   var key=root.name;
   for(int i=0;i<Routes.Length;i++){
    var route=Routes[i];
    if(key!=route.root)continue;
    var t=route.child==null ? root.transform : root.transform.Find(route.child);
    if(!t||!t.TryGetComponent<MeshRenderer>(out var r))continue;
    slot=i;routeCount++;
    Attach(r);
   }
  }
 }

 void Attach(MeshRenderer r){
   string name=r.name;
   var b=r.bounds;
   var p=b.center;
   float y=r.transform.eulerAngles.y;
   if(name=="扫帚")Place("broom",r,new Vector3(2.3534514f,0.4985370f,7.3989481f),Face(0f),new Vector3(1.1259317f,1.1855979f,0.8483373f));
   else if(name.StartsWith("园艺剪",StringComparison.Ordinal)) {
    if(name=="园艺剪" && Routes[slot].root=="新场景"){
     // The gate ItemPickup grants a broom only. Suppress the separate
     // ornamental mesh on that exact route, leaving the tool root intact.
     if(!r.forceRenderingOff){broomDecoration=r;r.forceRenderingOff=true;}
    }else if(p.y>10){
     // Mesh974 has a level ledge at Y 15.90369. Both loops and the pin
     // bear on this face, with the original pickup collider left in place.
     var rest=Face(5.95f)*Quaternion.Euler(87.374726f,0,0)*Face(-90);
     Place("shears",r,new Vector3(1.9785926f,15.9167583f,-121.6798328f),rest,new Vector3(.028f,.352f,.150f));
    }else{
     var rest=Face(-38)*Quaternion.Euler(90,0,0)*Face(-90);
     Place("shears",r,new Vector3(2.635f,-.0795f,7.372f),rest,new Vector3(.10f,1,.59f)*.29f);
    }
   }
   else if(name=="枯枝")Place("sprig",r,p,Face(-79),new Vector3(.286f,1.112f,.82f));
   else if(name=="茶具1")Place("tea",r,new Vector3(-15.6800000f,1.8515750f,-15.3100000f),Face(-65.842f),new Vector3(0.4660000f,0.1655500f,0.2280000f));
   else if(name=="石桌")Place("basin",r,p-Vector3.up*.012f,Face(y),new Vector3(1.67f,.685f,1.67f));
   else if(name.StartsWith("一支木船桨",StringComparison.Ordinal)){
    var sign=name.EndsWith("(1)",StringComparison.Ordinal)?1:-1;
    var up=new Vector3(sign*(b.size.x-.075f),b.size.y-.08f,-sign*(b.size.z-.1f));
    Place("oar",r,p,Quaternion.FromToRotation(Vector3.up,up)*Face(sign>0?-14.53f:-3.23f),new Vector3(.066f,up.magnitude+.085f,.175f));
   }
   else if(name.StartsWith("tengwan(easy).3",StringComparison.Ordinal)){
    if(p.y>14)Place("creeper",r,p,Face(y-90),new Vector3(.58f,2.6f,1.86f));
    else if(p.z<-80){
     var anchor=p.z>-98?p-Vector3.forward*.148f:p;
     Place("ivy",r,anchor,Face(y-90),new Vector3(.76f,3.58f,4.34f));
     // Child of the removable front dial vine only. Never touch its MeshFilter,
     // collider or saved state, nor the independent rear puzzle.
     if(Routes[slot].root=="E→F衔接：门前密码盘" && Routes[slot].child=="tengwan(easy).3 (1)")
      Place("weave",r,anchor,Face(y-90),new Vector3(0.18729040f,1.43708524f,3.99374869f));
    }
    else Place("creeper",r,p,Face(y-90),new Vector3(.65f,3.21f,2.34f));
   } else if(name=="pCube6" && (p-new Vector3(6.09f,1.74f,-135.09f)).sqrMagnitude<.04f){
    Place("ink",r,new Vector3(6.45f,2.211f,-135.11f),Face(-75),new Vector3(.183f,.216f,.296f),false);
        Place("lamp",null,new Vector3(2.2925f,3.0300f,-132.3808f),Face(13),new Vector3(.248f,.832f,.248f),false);
    Place("lamp",null,new Vector3(8.8806f,3.0351f,-131.3516f),Face(13),new Vector3(.248f,.832f,.248f),false);
   }
  }
 void Start(){
#if UNITY_EDITOR
  long begin=System.Diagnostics.Stopwatch.GetTimestamp();
#endif
  CollectSources();
  for(int i=0;i<2;i++){
   float x=i==0 ? 3.84f : 7.28f;
   if(Physics.Raycast(new Vector3(x,2.4f,-129.68f),Vector3.down,out RaycastHit hit,2.0f,~0,QueryTriggerInteraction.Ignore)&&hit.normal.y>.93f)
    Place("stone",null,hit.point+Vector3.up*.568f,Face(-11),new Vector3(.59f,1.15f,.64f),false);
  }
  geometry.Clear();
  distance=null;
#if UNITY_EDITOR
  int levels=0;
  foreach(var x in pairs)if(x.far)levels++;
  Debug.Log("G10 near/far pairs="+levels+" routes="+routeCount+" reused="+reused+" Start(ms)="+
   ((System.Diagnostics.Stopwatch.GetTimestamp()-begin)*1000.0/System.Diagnostics.Stopwatch.Frequency).ToString("F2"));
#endif
  Debug.Log("RENEWAL_ART "+pairs.Count+" renderers; "+looks.Count+" object families");
 }
 void LateUpdate(){
  foreach(var x in pairs){
   if(!x.src||!x.dst)continue;
   bool visible=x.src.enabled;
   if(x.dst.enabled!=visible)x.dst.enabled=visible;
   if(x.far && x.far.enabled!=visible)x.far.enabled=visible;
  }
 }
 void OnDestroy(){
  if(broomDecoration)broomDecoration.forceRenderingOff=false;
  foreach(var x in pairs)if(x.src)x.src.forceRenderingOff=false;
  foreach(var v in owned)if(v)Destroy(v);
 }
}
