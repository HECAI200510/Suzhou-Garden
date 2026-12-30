using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace C0_G05
{
    // Created once by the existing level0 pond. Every mesh is visual only.
    internal sealed class Banks : IDisposable
    {
        readonly List<Object> owned=new List<Object>(44);
        // One dormant set at most. Uploaded, geometry-only meshes have no scene,
        // renderer, material, camera, water level or save references.
        static Mesh[] spare;
        static bool spareCompact;
        Mesh[] parts;
        static void ReleaseSpare()
        {
            Application.lowMemory-=ReleaseSpare;
            if(spare==null)return;
            foreach(var mesh in spare)if(mesh)Object.Destroy(mesh);
            spare=null;
        }
        static bool Complete(Mesh[] meshes)
        {
            if(meshes==null)return false;
            foreach(var m in meshes)if(!m)return false;
            return true;
        }
        readonly List<Renderer> hidden=new List<Renderer>(164);
        readonly List<(Renderer original,Renderer stone)> arches=new List<(Renderer,Renderer)>(19);
        readonly Transform root;
        readonly Material rock,leaf;
        readonly bool compact;
        readonly Transform[] summer=new Transform[3];
        readonly Transform[] fall=new Transform[3];
        Transform mud;
        bool known,green;
        float front,back;
        int tris;
        static readonly int levels=Shader.PropertyToID("_Levels");
        T Keep<T>(T x) where T:Object {owned.Add(x);return x;}

        Material Make(string shader)
        {
            var s=Resources.Load<Shader>(shader);
            if(!s || !s.isSupported) return null;
            return Keep(new Material(s){name="G05 "+s.name,hideFlags=HideFlags.DontSave});
        }
        Transform New(string label, Transform parent)
        {
            var go=Keep(new GameObject(label){hideFlags=HideFlags.DontSave});
            go.transform.SetParent(parent,false);
            return go.transform;
        }
        Renderer Draw(Transform t,Mesh mesh,Material mat,bool shadow=false)
        {
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=mat;
            r.shadowCastingMode=shadow ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            tris+=(int)mesh.GetIndexCount(0)/3;
            return r;
        }
        void Retire(Renderer r)
        {
            if(!r.forceRenderingOff){hidden.Add(r);r.forceRenderingOff=true;}
        }
        internal Banks(GameObject[] roots, Transform parent, Texture wave, Texture shore)
        {
            root=New("C0_G05",parent);
            compact=Application.isMobilePlatform || QualitySettings.GetQualityLevel()==0 || SystemInfo.graphicsMemorySize<2200;
#if UNITY_EDITOR
            // Batch captures can apply quality in EnteredPlayMode, after this mesh was built.
            if(Application.isBatchMode && Environment.GetEnvironmentVariable("C0_LITE")=="1")compact=true;
#endif
            rock=Make("C0_G05/BankStone");
            leaf=Make("GardenBotany/JadeLeaves");
            bool warm=rock && leaf && compact==spareCompact && Complete(spare);
            parts=warm?spare:new Mesh[9];
            if(warm)
            {
                spare=null;
                Application.lowMemory-=ReleaseSpare;
                foreach(var mesh in parts)owned.Add(mesh);
            }
            else if(spare!=null)ReleaseSpare();
            if(rock)
            {
                rock.SetTexture("_Wave",wave);
                foreach(var go in roots)
                {
                    if(go.name!="Garden_Lake_Stair" || !go.TryGetComponent<Renderer>(out var stair))continue;
                    var m=stair.sharedMaterial;
                    if(m && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap"))rock.SetTexture("_Rock",m.GetTexture("_BaseMap"));
                }
                if(warm)
                {
                    Draw(New("C | Waterside rockery",root),parts[0],rock,!compact);
                    Draw(New("E | Island fringe",root),parts[1],rock,!compact);
                }
                else PlaceStones();
                Mud(wave,shore);
            }
            var canal=warm?null:new Stonework(502);
            for(int k=0;k<3;k++)
            {
                if(!warm){Plant(k,canal);continue;}
                summer[k]=New("Summer | pads "+k,root);
                Draw(summer[k],parts[2+k],leaf);
                fall[k]=New(k==0?"Dry slipway":"Late autumn | seed cups "+k,root);
                Draw(fall[k],parts[5+k],rock);
            }
            if(rock && !warm)parts[8]=Keep(new Stonework(56).Crossing());
            Mesh arch=parts[8];
            var group=new List<MeshRenderer>(164);
            foreach(var go in roots)
            {
                string name=go.name;
                if(name.StartsWith("C区",StringComparison.Ordinal))
                {
                    var c=go.transform;
                    var basin=c.Find("水");
                    var greenPier=c.Find("丁布（兴盛）");
                    var oldPier=c.Find("丁布（衰落）（沉石）");
                    if(basin && greenPier && oldPier){Visit(basin);Visit(greenPier);Visit(oldPier);}
                    else Visit(c);
                }
                else if(name.StartsWith("E区",StringComparison.Ordinal))
                {
                    var bridge=go.transform.Find("丁布");
                    Visit(bridge?bridge:go.transform);
                }
                else if(name.StartsWith("D→E",StringComparison.Ordinal))
                {
                    var pads=go.transform.Find("荷叶");
                    Visit(pads?pads:go.transform);
                }
            }
            void Visit(Transform branch)
            {
                branch.GetComponentsInChildren(true,group);
                foreach(var r in group)
                {
                    var t=r.transform;
                    if(!t.parent)continue;
                    string label=r.name;
                    // Only the old, disconnected pad assemblies and submerged decorative bloom.
                    if(leaf && ((label=="荷花" && t.parent.GetComponent<GardenLakeSurface>()) ||
                       (label.StartsWith("Mesh133",StringComparison.Ordinal) && Ancestor(t,"荷叶"))))
                    {
                        Retire(r);
                        continue;
                    }
                    if(!arch || !label.StartsWith("dingbu",StringComparison.Ordinal) || !Ancestor(t,"丁布",true))continue;
                    var s=t.lossyScale;
                    if(Mathf.Abs(s.x-.653f)>.01f || Mathf.Abs(s.y-2)>.01f || Mathf.Abs(s.z-2.8647f)>.01f)continue;
                    // Two prosperous treads share the same location in the original export.
                    if(t.parent.name=="丁布（兴盛）" && label=="dingbu (6)" && t.parent.Find("dingbu (2)"))
                    {
                        Retire(r);
                        continue;
                    }
                    var pier=New("G05 | arch",t);
                    pier.localScale=new Vector3(1f/s.x,1f/s.y,1f/s.z);
                    var model=Draw(pier,arch,rock,true);
                    model.enabled=r.enabled;
                    arches.Add((r,model));
                    Retire(r);
                }
            }
            Debug.Log("G05 | "+(compact?"compact":"detailed")+" | arches "+arches.Count+" | retired "+hidden.Count+" | all states "+tris+" triangles | warm "+warm);
        }
        static bool Ancestor(Transform t,string name,bool prefix=false)
        {
            for(var p=t.parent;p;p=p.parent)if(prefix?p.name.StartsWith(name):p.name==name)return true;
            return false;
        }
        void PlaceStones()
        {
            var c=new Stonework(507);
            c.EastWall();
            c.Quay();
            c.Terraces();
            // Follow the actual triangular banks. Leave the pavilion landing and oar axis open.
            c.Shelf(-8.93f,-24.37f,3.35f,1.46f,-.094f,1.26f);
            c.Shelf(-9.74f,-26.12f,2.64f,.32f,-.094f,1.16f);
            c.Shelf(-8.65f,-15.43f,3.35f,1.31f,-.094f,.98f);
            c.Shelf(-1.81f,-23.61f,2.51f,1.17f,-.094f,1.05f);
            c.Shelf(-.15f,-22.09f,1.73f,.63f,-.082f,1.18f);
            c.Shelf(-10.76f,-22.72f,2.69f,-.69f,-.082f,1.4f);
            c.Shelf(-1.33f,-25.77f,2.72f,-.51f,-.094f,1.28f);
            c.Shelf(2.60f,-27.33f,2.89f,-.23f,-.094f,1.21f);
            c.Shelf(4.12f,-25.12f,3.44f,1.54f,-.094f,1.22f);
            c.Shelf(4.34f,-22.28f,1.66f,1.33f,-.087f,1.28f);
            c.Shelf(5.72f,-32.4f,6.40f,1.51f,-.094f,1.06f);
            c.Shelf(5.92f,-39.6f,3.94f,1.46f,-.094f,.99f);
            // Bury the terrace, the long stone by the willow, and the far end of the wall.
            c.Shelf(.98f,-27.23f,2.4f,.05f,-.115f,.91f);
            c.Shelf(-2.21f,-24.72f,1.34f,.88f,-.123f,.80f);
            c.Shelf(-1.68f,-25.31f,1.26f,-.31f,-.116f,.73f);
            c.Shelf(5.49f,-36.52f,2.25f,1.51f,-.116f,1.06f);
            c.NorthFoot();
            c.TeaStair();
            c.WallTurn();
            Draw(New("C | Waterside rockery",root),parts[0]=Keep(c.Finish("Waterside")),rock,!compact);
            var e=new Stonework(513);
            e.Shelf(-8.82f,-65.20f,2.05f,.21f,.01f,.95f);
            e.Shelf(.22f,-63.91f,2.13f,-.24f,.00f,.97f);
            e.Shelf(1.47f,-65.60f,2.64f,1.45f,.08f,1.17f);
            e.Shelf(-10.39f,-70.25f,4.10f,1.61f,.03f,1.04f);
            e.Shelf(-8.55f,-79.55f,2.74f,-.32f,.01f,.96f);
            e.Shelf(-.51f,-79.22f,1.97f,1.26f,.08f,.95f);
            e.Shelf(8.9f,-44.68f,4.71f,1.55f,-.094f,1.21f);
            e.EastFoot();
            e.WestFoot();
            e.Landing();
            Draw(New("E | Island fringe",root),parts[1]=Keep(e.Finish("Island")),rock,!compact);
        }
        void Mud(Texture wave,Texture shore)
        {
            var clay=Resources.Load<TextAsset>("C0_G05/Clay");
            if(!clay || !shore)return;
            var silt=Make("C0_G05/Silt");
            if(!silt)return;
            var tile=Keep(new Texture2D(128,128,TextureFormat.R8,true,true){name="G05 clay",hideFlags=HideFlags.DontSave});
            tile.SetPixelData(clay.GetData<byte>(),0);
            tile.Apply(true,true);
            silt.SetTexture("_Wave",wave);
            silt.SetTexture("_Bank",shore);
            silt.SetTexture("_Clay",tile);
            var tide=Resources.Load<TextAsset>("C0_G05/Tide");
            if(tide && tide.GetData<byte>().Length==160*320)
            {
                var bed=Keep(new Texture2D(160,320,TextureFormat.R8,false,true)
                    {name="G05 historic waterlines",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave});
                bed.SetPixelData(tide.GetData<byte>(),0);
                bed.Apply(false,true);
                silt.SetTexture("_Tide",bed);
            }
            // Surveyed bed is level at -0.0914 m. Cover the two footprints only.
            const float y=-.079f;
            var m=Keep(new Mesh{name="G05 exposed silt",hideFlags=HideFlags.DontSave});
            m.vertices=new[]{
                new Vector3(-10.82f,y,-9.77f),new Vector3(6.42f,y,-9.77f),new Vector3(6.42f,y,-42.04f),new Vector3(-10.82f,y,-42.04f),
                new Vector3(-27.5f,y,-42.04f),new Vector3(17.5f,y,-42.04f),new Vector3(17.5f,y,-90),new Vector3(-27.5f,y,-90)};
            m.triangles=new[]{0,1,2,0,2,3,4,5,6,4,6,7};
            mud=New("Autumn | exposed silt",root);
            Draw(mud,m,silt);
        }
        void Plant(int k,Stonework canal)
        {
            // Keep the spent pods on the first lake together and use the
            // freed slot for the dry slipway. The same nine meshes are cached.
            var dry=k==2?new Stonework(504):canal;
            var pads=new GardenFronds(compact,525+k,"G05");
            int n=0;
            void Patch(float x,float z,int count,float scale,float angle,int flowers,int heads)
            {
                var center=new Vector3(x,0,z);
                if(heads>0)dry.Remnants(x,z,heads);
                var h=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                var v=new Vector3(-h.z,0,h.x);
                int total=compact?Mathf.CeilToInt(count*.64f):count;
                for(int j=0;j<total;j++)
                {
                    float a=2.39996f*j+.34f*n;
                    float size=scale*(.91f+.23f*Mathf.Sin(j*3.714f+1.3f*n));
                    // A compact raft with two strays, and taller stems only in the interior.
                    float radius=(j>=total-2?1.13f:.95f)*Mathf.Sqrt(j)*scale;
                    var p=center+(h*(.381f*Mathf.Cos(a))+v*(.249f*Mathf.Sin(a)))*radius;
                    bool lifted=j<total-2 && n%5==2;
                    pads.Pad(p-Vector3.up*(lifted?.008f:.009f)*size,size,lifted?2:0);
                    n++;
                    if(j==1 && flowers>0)pads.Lotus(p+v*.041f,size*1.07f,false);
                    if(j==4 && flowers>1)pads.Lotus(p-h*.053f,size*.94f,true);
                }
            }
            void Tuft(float x,float z,float scale)
            {
                var p=new Vector3(x,-.135f,z);
                pads.Rush(p,scale,true);
                pads.Rush(p+new Vector3(.18f,0,-.15f),scale*.81f,false);
            }
            if(k==0)
            {
                dry.Remnants(-3.74f,-18.89f,3);
                dry.Remnants(-7.68f,-15.51f,5);
                dry.Remnants(3.18f,-18.13f,4);
                Patch(-6.27f,-17.21f,12,1.05f,-.35f,1,6);
                Patch(-5.46f,-18.02f,6,.78f,.3f,0,0);
                Patch(3.96f,-16.98f,11,1.02f,-.81f,1,4);
                Patch(-1.99f,-18.54f,10,1.07f,.24f,2,5);
                Patch(-6.11f,-25.00f,13,1.09f,.02f,1,6);
                Patch(-3.63f,-26.29f,6,.93f,-.4f,0,3);
                Patch(4.82f,-29.24f,13,1.16f,1.54f,1,5);
                Patch(-8.61f,-29.72f,10,1.02f,1.14f,0,4);
                Tuft(-.58f,-21.68f,1.60f);Tuft(-8.76f,-22.74f,1.81f);
                Tuft(-1.37f,-26.73f,1.37f);Tuft(2.64f,-28.35f,1.66f);
                Tuft(5.27f,-18.15f,1.64f);Tuft(5.13f,-22.21f,1.41f);Tuft(2.71f,-18.10f,1.28f);
                Tuft(-8.3f,-24.4f,1.48f);Tuft(-7.41f,-16.48f,1.45f);
                Tuft(-2.12f,-24.73f,1.34f);Tuft(3.61f,-27.65f,1.55f);
                Tuft(-2.43f,-24.17f,1.42f);Tuft(-.99f,-22.48f,1.46f);
                Tuft(.92f,-27.51f,1.88f);Tuft(1.18f,-27.53f,1.32f);
                Tuft(-8.61f,-23.07f,1.23f);Tuft(-8.55f,-24.06f,1.68f);
                Patch(-2.94f,-24.53f,6,.76f,1.32f,0,0);
                dry=new Stonework(503);
                dry.BoatRest();
                Tuft(-2.33f,-10.61f,1.74f);Tuft(2.34f,-10.88f,1.55f);
            }
            else if(k==1)
            {
                Patch(4.70f,-37.1f,12,1.22f,1.71f,1,4);
                Patch(-8.56f,-36.02f,10,1.11f,1.19f,0,6);
                Patch(-8.91f,-39.29f,7,.97f,-.82f,1,3);
                // Sparse spent pods along bends. The landing, steps and oar axis stay open.
                dry.Remnants(1.84f,-36.46f,4);
                dry.Remnants(2.75f,-34.65f,2);
                dry.Remnants(-2.37f,-35.05f,4);
                dry.Remnants(-3.01f,-38.30f,2);
                dry.Remnants(-7.54f,-32.42f,3);
                Tuft(5.36f,-38.87f,1.46f);
                Tuft(5.14f,-36.36f,1.73f);Tuft(5.25f,-36.63f,1.25f);
                Tuft(5.27f,-32.80f,1.43f);Tuft(5.12f,-30.60f,1.24f);
            }
            else
            {
                Patch(7.35f,-45.28f,13,1.35f,1.26f,1,6);
                Patch(-10.85f,-47.21f,11,1.17f,-.67f,1,4);
                Patch(8.25f,-57.65f,12,1.19f,.86f,1,5);
                Patch(-8.15f,-61.52f,14,1.26f,-.73f,1,7);
                Patch(-.36f,-61.71f,9,1.09f,.41f,2,4);
                Patch(2.72f,-66.26f,8,1.05f,1.72f,0,3);
                Patch(-5.82f,-83.31f,10,1.04f,-.67f,1,3);
                dry.Remnants(-8.88f,-44.85f,5);
                dry.Remnants(-2.82f,-46.00f,2);
                dry.Remnants(2.85f,-48.23f,4);
                dry.Remnants(-8.10f,-54.75f,3);
                Tuft(10.77f,-55.38f,1.79f);Tuft(10.86f,-55.67f,1.48f);
                Tuft(10.33f,-61.00f,1.63f);Tuft(10.78f,-66.21f,1.71f);
                Tuft(-17.28f,-58.15f,1.75f);Tuft(-17.31f,-58.43f,1.43f);
                Tuft(-17.24f,-54.16f,1.72f);
                Tuft(-9.31f,-63.04f,1.48f);Tuft(1.17f,-63.24f,1.52f);
            }
            if(leaf)
            {
                summer[k]=New("Summer | pads "+k,root);
                var m=parts[2+k]=Keep(pads.Finish("G05 lotus "+k));
                Draw(summer[k],m,leaf);
                m.UploadMeshData(true);
            }
            if(rock)
            {
                fall[k]=New(k==0?"Dry slipway":"Late autumn | seed cups "+k,root);
                Draw(fall[k],parts[5+k]=Keep(dry.Finish("Reeds "+k)),rock);
            }
        }
        internal void Update(bool day,float near,float far)
        {
            foreach(var pair in arches) if(pair.original && pair.stone && pair.original.enabled!=pair.stone.enabled)
                pair.stone.enabled=pair.original.enabled;
            if(known && day==green && Mathf.Abs(front-near)<.0001f && Mathf.Abs(back-far)<.0001f)return;
            known=true;green=day;front=near;back=far;
            if(rock)rock.SetVector(levels,new Vector4(near,far,day?1:0,0));
            if(mud)mud.gameObject.SetActive(!day && near<-.075f);
            for(int i=0;i<summer.Length;i++)
            {
                float y=i==2?far:near;
                if(summer[i])
                {
                    // The sheet is tilted by RippleCourt when adjoining levels differ.
                    // Rotate each patch mesh about its outer edge. Gameplay depth remains unchanged.
                    float end=i==2?103.94f:9.84f;
                    float half=(far-near)*.5f;
                    float slope=Mathf.Abs(half)<.16f ? half/(i==2?61.90f:32.20f) : 0;
                    summer[i].localRotation=Quaternion.Euler(slope*57.29578f,0,0);
                    summer[i].localPosition=Vector3.up*(y-end*slope);
                    summer[i].gameObject.SetActive(day && y>.04f);
                }
                if(fall[i])
                {
                    if(i==0)fall[i].localPosition=Vector3.down*(.40f*Mathf.InverseLerp(.085f,.388f,near));
                    fall[i].gameObject.SetActive(!day && (i!=0 || near<.38f));
                }
            }
        }
        public void Dispose()
        {
            foreach(var r in hidden)if(r)r.forceRenderingOff=false;
            if(!Application.isEditor && Application.isPlaying && Complete(parts))
            {
                if(spare!=null)ReleaseSpare();
                foreach(var mesh in parts)owned.Remove(mesh);
                spare=parts;
                spareCompact=compact;
                Application.lowMemory+=ReleaseSpare;
            }
            parts=null;
            for(int k=owned.Count-1;k>=0;k--)if(owned[k])Object.Destroy(owned[k]);
        }
    }
}

