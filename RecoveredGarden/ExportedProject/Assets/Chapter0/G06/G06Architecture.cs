using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.SceneManagement;

// G06. Only local display filters and selected renderer slots change at runtime.
// The plaque, parent PhotoTarget, collider, player surfaces and era objects stay in place.
public sealed class G06Architecture : MonoBehaviour
{
    const string Site = "Assets/Scenes/level0.unity";
    const string Pavilion = "d9a1112e255940e18048e9f851dcab9a";
    readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
    readonly List<(MeshFilter filter, Mesh before)> shapes = new List<(MeshFilter, Mesh)>();
    readonly List<(MeshRenderer target, Material[] before, Material[] after)> swaps =
        new List<(MeshRenderer, Material[], Material[])>();
    readonly Dictionary<Material, Material> tones = new Dictionary<Material, Material>();
    Mesh moon;
    Material timber;
    Material terrace, joinery, posts, frame, surround;
    Mesh seat, straight, lozenge;
    int details, pavilionCount, ownerScene, panelCount;
    bool released;
    readonly List<MeshRenderer> replacedEnds = new List<MeshRenderer>(96);
    readonly List<MeshRenderer> gateParts = new List<MeshRenderer>(169);
    GameObject eaves, gateCarving;
    Material[] wall;
    Material[] summit;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
    }

    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.path == Site) Attach(scene);
    }

    public static G06Architecture Attach(Scene scene)
    {
        if (!Application.isPlaying || !scene.IsValid() || !scene.isLoaded || scene.path != Site) return null;
        var roots = scene.GetRootGameObjects();
        foreach (var root in roots)
            if (root.TryGetComponent<G06Architecture>(out var present)) return present;
        // Ordinary scene ownership matters: DontSave can keep the controller past a scene swap.
        var go = new GameObject("C0_G06");
        SceneManager.MoveGameObjectToScene(go, scene);
        var pass = go.AddComponent<G06Architecture>();
        pass.ownerScene=scene.handle;
        SceneManager.sceneUnloaded += pass.OnSceneUnloaded;
        try { pass.Install(roots); }
        catch (Exception e)
        {
            pass.Restore();
            Destroy(go);
            Debug.LogWarning("G06 retained original architecture. " + e.Message);
            return null;
        }
        finally { pass.buffers=null; }
        return pass;
    }

    T Keep<T>(T obj) where T : UnityEngine.Object
    {
        obj.hideFlags = HideFlags.None;
        owned.Add(obj);
        return obj;
    }

    // Each Unity setter below synchronously copies its slice; UploadMeshData drops the CPU copy.
    // Reuse the largest allocation for the following six meshes, then drop it on leaving Attach.
    sealed class DecodeBuffers
    {
        public byte[] raw;
        public Vector3[] vectors;
        public Color32[] colors;
        public ushort[] indices;
    }
    DecodeBuffers buffers = new DecodeBuffers();

    byte[] Inflate(TextAsset data, int capacity, out int end)
    {
        if (buffers.raw==null || buffers.raw.Length<capacity) buffers.raw=new byte[capacity];
        var raw=buffers.raw;
        using (var source = new MemoryStream(data.bytes, false))
        using (var inflate = new DeflateStream(source, CompressionMode.Decompress))
        {
            end=0;
            while (end<capacity)
            {
                int read=inflate.Read(raw,end,capacity-end);
                if (read==0) break;
                end+=read;
            }
            if (end==capacity && inflate.ReadByte()!=-1)
                throw new InvalidDataException("G06 mesh size exceeds its reserve");
            return raw;
        }
    }

    // Little-endian packed coordinates. No seek per component or extra unpacked copy.
    Mesh ReadMesh(byte[] raw, int end, ref int pos, float inv, string label, out int triangles, bool packed = false)
    {
        if (pos > end-8) throw new InvalidDataException(label);
        int count = BitConverter.ToInt32(raw, pos), n = BitConverter.ToInt32(raw, pos+4);
        pos += 8;
        if (count < 3 || count >= 65535 || n < 3 || n%3!=0 ||
            pos+count*13L+n*2L>end) throw new InvalidDataException(label);
        if (packed)
        {
            // Three signed 16-bit deltas per point. Reconstruct them in the same buffer.
            int start=pos+6, limit=pos+6*count;
            for (int k=start;k<limit;k+=2)
            {
                int next=raw[k]+raw[k-6]+((raw[k+1]+raw[k-5])<<8);
                raw[k]=unchecked((byte)next);
                raw[k+1]=unchecked((byte)(next>>8));
            }
        }
        if (buffers.vectors==null || buffers.vectors.Length<count)
        {
            buffers.vectors = new Vector3[count];
            buffers.colors = new Color32[count];
        }
        if (buffers.indices==null || buffers.indices.Length<n) buffers.indices=new ushort[n];
        var vectors=buffers.vectors;
        var colors=buffers.colors;
        var indices=buffers.indices;
        int side=pos+count*6, tint=side+count*3, elements=tint+count*4;
        Buffer.BlockCopy(raw, elements, indices, 0, 2*n);
        for (int i=0; i<n; ++i)
            if (indices[i] >= count) throw new InvalidDataException(label);

        for (int i=0; i<count; i++,pos+=6)
            vectors[i] = new Vector3((short)(raw[pos] | raw[pos+1]<<8)*inv,
                (short)(raw[pos+2] | raw[pos+3]<<8)*inv, (short)(raw[pos+4] | raw[pos+5]<<8)*inv);
        var m = Keep(new Mesh { name = label });
        m.SetVertices(vectors,0,count);

        // Mesh has copied the positions. Reuse the same managed slice for its normals.
        for (int i=0; i<count; i++,side+=3,tint+=4)
        {
            int x=(sbyte)raw[side], y=(sbyte)raw[side+1], z=(sbyte)raw[side+2];
            float len=(float)Math.Sqrt(x*x+y*y+z*z);
            vectors[i] = len>0f ? new Vector3(x/len,y/len,z/len) : Vector3.zero;
            colors[i] = new Color32(raw[tint],raw[tint+1],raw[tint+2],raw[tint+3]);
        }
        pos=elements+2*n;
        m.SetNormals(vectors,0,count);
        m.SetColors(colors,0,count);
        m.SetIndices(indices, 0, n, MeshTopology.Triangles, 0, true);
        m.UploadMeshData(true);
        triangles = n/3;
        return m;
    }

    Material Finish(int kind, string label)
    {
        var mat=Keep(new Material(timber) { name = label });
        mat.SetFloat("_Kind",kind);
        return mat;
    }

    void Replace(MeshRenderer r, Material mat, Mesh shape = null, bool panel = false)
    {
        if (!r || !r.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) return;
        var before=r.sharedMaterials;
        if (before.Length!=1) return;
        if (shape)
        {
            if (r.isPartOfStaticBatch) return;
            shapes.Add((mf,mf.sharedMesh));
            mf.sharedMesh=shape;
        }
        var next = new[]{mat};
        swaps.Add((r,before,next));
        r.sharedMaterials=next;
        if (panel) ++panelCount; else ++details;
    }

    // These are the two original mounted panels. The fallen panel belongs to the wipe interaction.
    // Resolve both before touching either. A changed layout or a different painting keeps its own material.
    void MountedPanels(Transform court)
    {
        if (!timber.HasProperty("_MountedInk")) return;
        var summer=court.Find("丁布（兴盛）/牌子");
        var repaired=court.Find("丁布（衰落）（沉石）/牌子 (1)");
        if (!summer || !repaired || !summer.TryGetComponent<MeshRenderer>(out var a) ||
            !repaired.TryGetComponent<MeshRenderer>(out var b)) return;
        var source=a.sharedMaterial;
        if (!source || b.sharedMaterial!=source || !source.HasProperty("_BaseMap")) return;
        var art=source.GetTexture("_BaseMap");
        if (!art || art.name!="standardSurface1_Base_color") return;
        var finish=Finish(15,"G06 | original inscription");
        finish.SetTexture("_Grain",art);
        Replace(a,finish,panel:true);
        Replace(b,finish,panel:true);
    }

    void TeaCourt(Transform area)
    {
        var asset = Resources.Load<TextAsset>("G06/TeaSeat");
        if (!asset) return;
        var data = Inflate(asset,96000,out int end);
        int offset=0;
        const float inv=1f/65536;
        seat=ReadMesh(data,end,ref offset,inv,"G06 | tea bench",out _);
        straight=ReadMesh(data,end,ref offset,inv,"G06 | paired mullions",out _);
        lozenge=ReadMesh(data,end,ref offset,inv,"G06 | rhombus",out _);
        var wornSeat=ReadMesh(data,end,ref offset,inv,"G06 | broken backrest",out _);
        if (offset!=end) throw new InvalidDataException("Tea seat");
        terrace=Finish(8,"G06 | garden pavers");
        joinery=Finish(9,"G06 | tea court");
        posts=Finish(10,"G06 | railing finials");
        var deck=area.Find("平台/Mesh961 (2)");
        if (deck && deck.TryGetComponent<MeshRenderer>(out var top))
        {
            var old=top.sharedMaterials;
            if (old.Length==2)
            {
                var next=new[]{summit[3],terrace};
                swaps.Add((top,old,next));
                top.sharedMaterials=next;
                ++details;
            }
        }
        var table=area.Find("wanhao");
        if (table && table.TryGetComponent<MeshRenderer>(out var tea))
            Replace(tea,joinery,seat);
        var damaged=area.Find("pousui/polySurface5");
        if (damaged && damaged.TryGetComponent<MeshRenderer>(out var rest))
            Replace(rest,joinery,wornSeat);
        foreach (Transform t in area)
        {
            string id=t.name;
            if (!id.StartsWith("meirenkaopousun",StringComparison.Ordinal)) continue;
            var bars=t.Find("pCube10/polySurface2");
            var postsRoot=t.Find("pCylinder1");
            bool diamond=id.EndsWith("(1)") || id.EndsWith("(3)") || id.EndsWith("(4)") || id.EndsWith("(6)");
            if (bars && bars.TryGetComponent<MeshRenderer>(out var screen))
                Replace(screen,joinery,diamond?lozenge:straight);
            if (postsRoot && postsRoot.TryGetComponent<MeshRenderer>(out var post)) Replace(post,posts);
        }
    }

    void Entrance(Transform root)
    {
        // The original 3D inscription has a separate renderer, outside all changes below.
        var tablet = root.Find("__007_1/___284_1/Mesh5213");
        if (!tablet || !tablet.TryGetComponent<MeshRenderer>(out var r)) return;
        var old = r.sharedMaterials;
        if (old.Length!=6 || !old[0] || old[0].name!="Concrete_Aggregate_Smoke") return;
        frame=Finish(11,"G06 | carved granite");
        surround=Finish(12,"G06 | granite arris");
        var next=(Material[])old.Clone();
        next[0]=frame; next[4]=surround; next[5]=surround;
        var carved = root.Find("__007_1/___284_1");
        if (carved)
        {
            var brackets=Finish(14,"G06 | weathered bracket");
            var trim=carved.GetComponentsInChildren<MeshRenderer>(true);
            if (BatchGate(carved, trim) && old[2] && old[2].name=="_16") next[2]=surround;
            foreach (var support in trim)
            {
                var partName=support.name;
                if (!partName.StartsWith("Mesh52",StringComparison.Ordinal) &&
                    !partName.StartsWith("Mesh519",StringComparison.Ordinal)) continue;
                var slots=support.sharedMaterials;
                if (slots.Length<1 || !slots[0] || slots[0].name!="Color_B11") continue;
                var after=(Material[])slots.Clone();
                after[0]=brackets;
                swaps.Add((support,slots,after));
                support.sharedMaterials=after;
            }
        }
        swaps.Add((r,old,next));
        r.sharedMaterials=next;
        ++details;
    }

    // The arch and interface lettering are independent. Never touch static batches or the four
    // tall sloping corner pieces. Fail closed if the artist changes any of the five packs.
    bool BatchGate(Transform carved, MeshRenderer[] trim)
    {
        Vector3 scale=carved.lossyScale;
        if (scale.x<=0 || scale.y<=0 || scale.z<=0 ||
            Vector3.Dot(carved.right,new Vector3(-.01629f,0,.99987f))<.999999f ||
            Vector3.Dot(carved.up,Vector3.up)<.999999f) return false;
        int triangles=0;
        foreach (var r in trim)
        {
            if (!r.enabled || r.forceRenderingOff || r.isPartOfStaticBatch) continue;
            var material=r.sharedMaterial;
            if (!material || material.name!="Color_002" ||
                !r.TryGetComponent<MeshFilter>(out var filter)) continue;
            var mesh=filter.sharedMesh;
            if (!mesh || mesh.vertexCount==534 || mesh.subMeshCount!=1) continue;
            var bounds=r.bounds;
            if (bounds.size.y>.13f) continue;
            var pt=bounds.center;
            if (pt.y<2.52f || pt.y>2.92f || Mathf.Abs(pt.x-2.932f)>2.2f ||
                Mathf.Abs(pt.z-13.33f)>.55f) continue;
            triangles+=(int)mesh.GetIndexCount(0)/3;
            gateParts.Add(r);
        }
        var source=gateParts.Count==169 && triangles==58270 ? Resources.Load<TextAsset>("G06/Dougong") : null;
        if (!source) { gateParts.Clear(); return false; }
        int offset=0;
        var data=Inflate(source,523112,out int end);
        var meshCopy=ReadMesh(data,end,ref offset,1f/8192f,"G06 | gate supports and forecourt",out int count,true);
        if (offset!=end || count!=17764) { gateParts.Clear(); return false; }
        CombineDisplay(carved,gateParts,new Vector3(2.932f,2.7f,13.33f),meshCopy,
                       Finish(13,"G06 | stone consoles"),"G06 | gate supports",out gateCarving,true);
        return true;
    }

    static void CombineDisplay(Transform parent, List<MeshRenderer> sources, Vector3 position,
                               Mesh mesh, Material paint, string label, out GameObject node, bool parentAxes=false)
    {
        node=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
        node.layer=sources[0].gameObject.layer;
        SceneManager.MoveGameObjectToScene(node,parent.gameObject.scene);
        if (parentAxes)
        {
            // Use the measured parent axes. SetParent(true) would shear the ornament here.
            var s=parent.lossyScale;
            node.transform.SetParent(parent,false);
            node.transform.localScale=new Vector3(1f/s.x,1f/s.y,1f/s.z);
            node.transform.position=position;
        }
        else
        {
            node.transform.position=position;
            node.transform.SetParent(parent,true);
        }
        node.GetComponent<MeshFilter>().sharedMesh=mesh;
        var merged=node.GetComponent<MeshRenderer>();
        merged.sharedMaterial=paint;
        merged.shadowCastingMode=sources[0].shadowCastingMode;
        merged.renderingLayerMask=sources[0].renderingLayerMask;
        foreach (var r in sources) r.forceRenderingOff=true;
    }

    // These are six runs of sixteen independent clay drips, never platform or trigger meshes.
    // The combined shell is authored in metres around the surveyed centre of the lookout.
    bool BatchDrips(Transform upper, MeshRenderer[] parts)
    {
        var source = Resources.Load<TextAsset>("G06/Eaves");
        if (!source) return false;
        var targets = new List<MeshRenderer>(96);
        foreach (var r in parts)
        {
            if (!r.enabled || r.forceRenderingOff || r.isPartOfStaticBatch ||
                !r.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
            var m=mf.sharedMesh;
            if ((m.vertexCount!=602 && m.vertexCount!=604) || m.subMeshCount!=1 ||
                m.GetIndexCount(0)!=1200 || !r.sharedMaterial || r.sharedMaterial.name!="_StandingSeam_Green_1") continue;
            var pt = r.bounds.center;
            if (pt.y<18f || pt.y>18.5f || Mathf.Abs(pt.x-3.553f)>3 || Mathf.Abs(pt.z+121.989f)>3) continue;
            targets.Add(r);
        }
        if (targets.Count!=96) return false;
        int offset=0;
        var bytes=Inflate(source,320000,out int length);
        var drip=ReadMesh(bytes,length,ref offset,1f/8192f,"G06 | clay drips and rafters",out _);
        if (offset!=length) return false;
        var paint=Finish(13,"G06 | clay lip and undersides");
        replacedEnds.AddRange(targets);
        CombineDisplay(upper,replacedEnds,new Vector3(3.553f,18f,-121.989f),drip,paint,
                       "G06 | carved eaves",out eaves);
        return true;
    }

    void Install(GameObject[] roots)
    {
        var shader = Resources.Load<Shader>("G06/LimeTimber");
        var file = Resources.Load<TextAsset>("G06/Moon");
        var field = Resources.Load<TextAsset>("G06/Grain");
        var pixels = field ? field.bytes : null;
        if (!shader || !shader.isSupported || !file || pixels == null || pixels.Length != 128 * 128 * 3)
            throw new InvalidDataException("G06 render resources unavailable");
        int cursor = 0;
        var raw = Inflate(file,850000,out int end);
        moon = ReadMesh(raw,end,ref cursor,1f/(8192f*4.41092f),"G06 | Moon and breeze",out int triangles);
        if (cursor!=end) throw new InvalidDataException("Moon length");
        var grain = Keep(new Texture2D(128, 128, TextureFormat.RGB24, true, true)
        {
            name = "G06 | pore, grain and wash", wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear, anisoLevel = 2
        });
        // The file stores the base level only. Apply builds the smaller mip levels.
        grain.SetPixelData<byte>(pixels, 0);
        grain.Apply(true, true);
        timber = Keep(new Material(shader) { name = "G06 | eight hips" });
        timber.SetTexture("_Grain", grain);
        wall = new Material[3];
        for (int i = 0; i < wall.Length; ++i)
        {
            wall[i] = Keep(new Material(timber) { name = "G06 | wall " + i });
            wall[i].SetFloat("_Kind", i + 1);
        }
        summit = new Material[4];
        for (int i = 0; i < summit.Length; ++i)
        {
            summit[i] = Keep(new Material(timber) { name = "G06 | ridge pavilion " + i });
            summit[i].SetFloat("_Kind", 4 + i);
        }
        int walls = 0, halls = 0, high = 0;
        foreach (var root in roots)
        {
            switch (root.name)
            {
                case "大门": Entrance(root.transform); break;
                case "C区：藕香水榭（对景·东岸）": TeaCourt(root.transform); MountedPanels(root.transform); break;
                case "D区：月到风来亭（对景·西岸）":
                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) Fit(r);
                    break;
                case "F→G衔接：自动爬山CG":
                    var upper = root.transform.Find("mountain/小亭子3__2_");
                    if (upper)
                    {
                        var parts=upper.GetComponentsInChildren<MeshRenderer>(true);
                        bool batch=BatchDrips(upper,parts);
                        foreach (var r in parts)
                            if ((batch && r.forceRenderingOff && replacedEnds.Contains(r)) || Summit(r)) ++high;
                    }
                    break;
                case "WestWall_PCG": case "EastWall_PCG": case "SouthWall_PCG":
                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (!r.name.StartsWith("Wall_", StringComparison.Ordinal)) continue;
                        if (Retone(r, true)) ++walls;
                    }
                    break;
                case "SM_temple": case "SM_watchtower": case "SM_shrine": case "SM_pagoda":
                    if (root.TryGetComponent<MeshRenderer>(out var selected) && Retone(selected, false)) ++halls;
                    break;
            }
        }
        Debug.Log($"G06_ARCH pavilions={pavilionCount} tris={triangles} wallParts={walls} halls={halls} summit={high} teaGate={details} otherFilters={shapes.Count-pavilionCount} dripBatch={replacedEnds.Count} gateBatch={gateParts.Count} panels={panelCount}");
    }

    void Fit(MeshRenderer r)
    {
        if (r.name != "default" || !r.transform.parent ||
            !r.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh || mf.sharedMesh.name != "default") return;
        var parent = r.transform.parent.name;
        if (parent != Pavilion && parent != Pavilion + " (1)" && parent != Pavilion + " (2)") return;
        if ((r.transform.lossyScale - Vector3.one * 4.41092f).sqrMagnitude > .0001f) return;
        var old = r.sharedMaterials;
        if (old.Length != 1 || !old[0] || (old[0].name != "Material_1" && old[0].name != "Material")) return;
        var next = new[] { timber };
        shapes.Add((mf, mf.sharedMesh));
        ++pavilionCount;
        swaps.Add((r, old, next));
        mf.sharedMesh = moon;
        r.sharedMaterials = next;
    }

    // Existing hexagonal lookout. Keep the climbing mesh, vines and trigger off this list.
    bool Summit(MeshRenderer r)
    {
        var old = r.sharedMaterials;
        var next = (Material[])old.Clone();
        bool changed = false;
        for (int i = 0; i < old.Length; ++i)
        {
            if (!old[i]) continue;
            switch (old[i].name)
            {
                case "_StandingSeam_Green_1": next[i] = wall[2]; break;
                case "_StandingSeam_Metal_Roof_1": next[i] = wall[1]; break;
                case "_DarkRed_": next[i] = summit[0]; break;
                case "_Brown_1": case "_DarkSlateGray_1": case "_Sienna_": next[i] = summit[1]; break;
                case "FrontColor": case "FrontColor_0": case "_Silver_":
                    next[i] = old.Length == 1 ? summit[2] : summit[1]; break;
                case "_1": case "_Terrazzo_": next[i] = summit[3]; break;
                default: continue;
            }
            changed = true;
        }
        if (changed)
        {
            swaps.Add((r, old, next));
            r.sharedMaterials = next;
        }
        return changed;
    }

    bool Retone(MeshRenderer r, bool isWall)
    {
        var old = r.sharedMaterials;
        var next = (Material[])old.Clone();
        bool changed = false;
        for (int i = 0; i < old.Length; ++i)
        {
            if (!old[i]) continue;
            Material m = null;
            if (isWall)
            {
                switch (old[i].name)
                {
                    case "GardenWall_Plaster": m = wall[0]; break;
                    case "GardenWall_Stone": m = wall[1]; break;
                    case "GardenWall_Tile": m = wall[2]; break;
                }
            }
            else m = Hall(old[i]);
            if (!m) continue;
            next[i] = m; changed = true;
        }
        if (!changed) return false;
        swaps.Add((r, old, next));
        r.sharedMaterials = next;
        return true;
    }

    Material Hall(Material source)
    {
        if (tones.TryGetValue(source, out var found)) return found;
        if (!source.HasProperty("_BaseColor")) return null;
        Color tint;
        float gloss;
        switch (source.name)
        {
            case "M_wood_beams 1": case "M_wood_beams_new": case "M_wood_beams_02":
            case "M_wood_texture": case "M_wood_texture 1": case "M_woodparts": case "M_pillarparts":
                tint = new Color(.79f,.71f,.69f); gloss = .24f; break;
            case "M_wall_clean_base 1":
                tint = new Color(1.035f,1.05f,1.06f); gloss = .085f; break;
            case "M_rooftiles": case "M_rooftiles_fareast": case "M_rooftop_metal":
                tint = new Color(.74f,.83f,.89f); gloss = .21f; break;
            default: return null;
        }
        // Preserve original maps, UVs, normal maps, window treatments and light probes.
        var mat = Keep(new Material(source) { name = "G06 | " + source.name });
        mat.SetColor("_BaseColor", source.GetColor("_BaseColor") * tint);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", gloss);
        tones.Add(source, mat);
        return mat;
    }

    void OnSceneUnloaded(Scene closing)
    {
        // Fallback for a controller that was detached before unload. Match the original
        // scene handle, not its path: a reload can already have another level0 in flight.
        if (closing.handle!=ownerScene) return;
        Restore();
        if (this && Application.isPlaying) Destroy(gameObject);
    }

    void OnDestroy() { Restore(); }
    void Restore()
    {
        if (released) return;
        released=true;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        if (gateCarving && Application.isPlaying)
        {
            gateCarving.SetActive(false);
            Destroy(gateCarving);
        }
        foreach (var r in gateParts) if (r) r.forceRenderingOff=false;
        gateParts.Clear();
        if (eaves && Application.isPlaying)
        {
            eaves.SetActive(false);
            Destroy(eaves);
        }
        foreach (var r in replacedEnds) if (r) r.forceRenderingOff=false;
        replacedEnds.Clear();
        foreach (var item in shapes)
            if (item.filter && owned.Contains(item.filter.sharedMesh)) item.filter.sharedMesh = item.before;
        foreach (var item in swaps)
        {
            if (!item.target) continue;
            var now = item.target.sharedMaterials;
            for (int i = 0; i < now.Length && i < item.after.Length; ++i)
                if (item.before[i] != item.after[i] && now[i] == item.after[i]) now[i] = item.before[i];
            item.target.sharedMaterials = now;
        }
        // Keep() only records objects allocated here. Source meshes, shader, UI and
        // TextAssets are never added. Never delete an imported asset on editor teardown.
        foreach (var obj in owned)
        {
            if (!obj) continue;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                if (!UnityEditor.EditorUtility.IsPersistent(obj)) DestroyImmediate(obj);
                continue;
            }
#endif
            Destroy(obj);
        }
        owned.Clear(); swaps.Clear(); shapes.Clear(); tones.Clear();
    }
}

