    // Mobile-only playback of the five original screen-wall meshes. GWA2 stores the
    // recovered 24 fps local positions and winding, with static channels shared.
    private sealed class GardenWallPiece
    {
        internal Mesh mesh;
        internal MeshFilter owner;
        internal int vertices, indices, frames;
        internal Vector3[] positions, expanded;
        internal int[] order;
        internal float[] samples;
        internal ushort[] faces;
        internal bool staticPoints, staticFaces;
        internal GardenWallPiece(System.IO.BinaryReader input, int count, Transform root)
        {
            int n=input.ReadInt32();
            vertices=input.ReadInt32();
            indices=input.ReadInt32();
            staticFaces=input.ReadInt32()!=0;
            staticPoints=input.ReadInt32()!=0;
            frames=count;
            if(vertices<1 || vertices>1000 || indices<3 || indices>6000 || indices%3!=0)
                throw new System.IO.InvalidDataException("Unexpected wall topology.");
            foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
                if(f.name=="polySurfaceShape"+n){owner=f;break;}
            if(!owner) throw new System.IO.InvalidDataException("Missing screen wall filter "+n);
            positions=new Vector3[vertices];
            expanded=new Vector3[indices];
            order=new int[indices];
            samples=new float[3*vertices*(staticPoints ? 1 : frames)];
            faces=new ushort[indices*(staticFaces ? 1 : frames)];
            for(int i=0;i<frames;i++){
                if(i==0 || !staticPoints)
                    for(int j=0;j<3*vertices;j++)samples[i*vertices*3+j]=input.ReadSingle();
                if(i==0 || !staticFaces)
                    for(int j=0;j<indices;j++)faces[i*indices+j]=input.ReadUInt16();
            }
            for(int i=0;i<indices;i++)order[i]=i;
            mesh=new Mesh { name="Mobile screen wall "+n };
            if(!staticPoints || !staticFaces)mesh.MarkDynamic();
            owner.sharedMesh=mesh;
            UpdateFrame(0f,true);
        }
        internal void UpdateFrame(float pos,bool initial=false)
        {
            if(!initial && staticPoints && staticFaces)return;
            pos=Mathf.Clamp(pos,0,frames-1);
            int a=staticPoints ? 0 : Mathf.FloorToInt(pos);
            int b=staticPoints ? 0 : Mathf.Min(frames-1,a+1);
            float fraction=staticPoints ? 0 : pos-a;
            for(int i=0;i<vertices;i++){
                int p=(a*vertices+i)*3,q=(b*vertices+i)*3;
                positions[i]=new Vector3(
                    Mathf.LerpUnclamped(samples[p],samples[q],fraction),
                    Mathf.LerpUnclamped(samples[p+1],samples[q+1],fraction),
                    Mathf.LerpUnclamped(samples[p+2],samples[q+2],fraction));
            }
            int offset=staticFaces ? 0 : Mathf.RoundToInt(pos)*indices;
            for(int i=0;i<indices;i++)expanded[i]=positions[faces[offset+i]];
            mesh.vertices=expanded;
            if(initial)mesh.triangles=order;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }
    private GardenWallPiece[] wall;
    private int sampleRate;
    private void Awake()
    {
        var cache=Resources.Load<TextAsset>("GardenWallFrames");
        if(!cache){Debug.LogError("No mobile wall cache");return;}
        using(var stream=new System.IO.MemoryStream(cache.bytes))
        using(var r=new System.IO.BinaryReader(stream)){
            if(r.ReadInt32()!=0x32415747)throw new System.IO.InvalidDataException("Wall signature");
            int total=r.ReadInt32(), count=r.ReadInt32();
            sampleRate=r.ReadInt32();
            if(total!=5 || count!=200 || sampleRate!=24)
                throw new System.IO.InvalidDataException("Wall header");
            wall=new GardenWallPiece[total];
            for(int i=0;i<total;i++)wall[i]=new GardenWallPiece(r,count,transform);
            if(stream.Position!=stream.Length)throw new System.IO.InvalidDataException("Wall data length");
            Debug.Log("RENEWAL MOBILE WALL ready 5 x 200");
        }
    }
    private void OnDestroy()
    {
        if(wall!=null)foreach(var p in wall)if(p!=null && p.mesh)Destroy(p.mesh);
    }