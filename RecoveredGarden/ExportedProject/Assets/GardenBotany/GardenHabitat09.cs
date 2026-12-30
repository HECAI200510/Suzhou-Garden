using UnityEngine;

// level0 planting plan, four samples per metre. One linear control atlas for both eras.
// R worn verge, G canopy, B damp ground, A wall foot. No physics scans or scene writes.
internal sealed class GardenHabitat09
{
    const int Scale=4, Width=160, Height=640;
    const int West=-24, South=-144;
    readonly Color32[] pixels=new Color32[Width*Height];

    // Outside G06's edging. XZ centre, scatter radius, and height, in metres.
    // The same centres tint the soil and place the small crowns above it.
    internal static readonly Vector4[] Verge={
        new Vector4(18.75f,8.50f,.56f,.24f),
        new Vector4(17.94f,8.86f,.38f,.18f),
        new Vector4(16.72f,8.74f,.57f,.21f),
        new Vector4(14.29f,9.70f,.44f,.22f),
        new Vector4(13.69f,9.83f,.22f,.16f),
        new Vector4(12.12f,11.29f,.36f,.17f),
        new Vector4(12.99f,11.64f,.21f,.12f),
        new Vector4(9.27f,12.43f,.26f,.111f),
        new Vector4(8.84f,11.92f,.24f,.159f),
        new Vector4(8.14f,12.40f,.19f,.117f),
        new Vector4(7.08f,12.74f,.15f,.14f),
        new Vector4(6.56f,13.00f,.137f,.117f),
        new Vector4(6.45f,13.23f,.11f,.088f),
        new Vector4(8.01f,13.40f,.18f,.084f),
        new Vector4(-.492f,11.844f,.078f,.071f),
        new Vector4(-1.01f,11.768f,.103f,.077f),
        new Vector4(-1.19f,11.778f,.088f,.073f),
        new Vector4(-2.24f,11.337f,.084f,.061f),
        new Vector4(-3.05f,11.008f,.076f,.07f)
    };
    void Outside()
    {
        // Mottled canopy shade, moss by the wall and two worn shoulders.
        // Feather before the last atlas texel so clamp cannot form a stripe.
        Mark(0,6.23f,13.47f,8.75f,13.09f,.52f,.59f);
        Mark(0,8.75f,13.09f,11.12f,12.39f,.64f,.51f);
        Mark(3,6.12f,13.58f,6.15f,14.85f,.49f,.91f);
        Mark(3,5.85f,12.39f,5.99f,13.31f,.92f,.93f);
        Mark(2,6.16f,12.35f,7.80f,12.51f,1.24f,.79f);
        Mark(3,-.54f,10.19f,-2.04f,10.45f,.84f,.96f);
        Mark(3,-2.04f,10.45f,-4.17f,10.42f,.62f,.87f);
        Mark(2,-.87f,10.34f,-3.02f,10.56f,1.08f,.93f);
        Mark(2,-.94f,11.61f,-1.46f,11.70f,.55f,.74f);
        Mark(0,-.74f,11.52f,-2.61f,11.62f,.53f,.54f);
        Mark(1,13.25f,9.94f,14.28f,10.26f,1.55f,.82f);
        Mark(2,10.15f,11.17f,13.18f,10.93f,1.49f,.84f);
        Mark(1,9.53f,11.30f,11.80f,11.69f,1.12f,.72f);
        Mark(1,7.74f,11.66f,8.11f,12.70f,.91f,.85f);
        Mark(1,-.72f,10.67f,-1.46f,11.48f,.94f,.75f);
        foreach(var m in Verge)
        {
            if(m.x>15)continue;
            Mark(3,m.x,m.y,m.x+.14f,m.y-.05f,m.z+.34f,.89f);
            Mark(1,m.x-.22f,m.y+.1f,m.x+.17f,m.y,m.z+.51f,.68f);
        }
    }
    public GardenHabitat09()
    {
        Outside();
        // Screen, side passage, gallery and branch pickup. Strokes describe footfall,
        // not paving geometry. Small breaks keep the surface from becoming a new path.
        Mark(0,2.38f,12,2.4f,9.17f,1.08f,.76f);
        Mark(0,2.4f,9.29f,.46f,8.8f,.95f,.63f);
        Mark(0,.46f,8.8f,.61f,4.72f,.88f,.60f);
        Mark(0,.61f,4.72f,.42f,.23f,1.14f,.56f);
        Mark(0,.42f,.23f,-1.25f,-3.92f,1.16f,.58f);
        Mark(0,-1.25f,-3.92f,-5.88f,-5.1f,1.32f,.64f);
        // B2. The stone table's west edge remains shaded, the passage runs east.
        Mark(0,-2.71f,-2.13f,-1.86f,-1.19f,.93f,.56f);
        Mark(0,-1.86f,-1.19f,-1.24f,1.91f,1.19f,.69f);
        Mark(0,-1.24f,1.91f,-.62f,3.05f,.87f,.52f);
        Mark(0,-5.88f,-5.1f,-9.45f,-5.76f,1.09f,.71f);
        Mark(0,-9.45f,-5.76f,-12.3f,-10.56f,1.08f,.60f);
        Mark(0,-13.0f,-11.32f,-14.74f,-14.4f,1.12f,.60f);
        Mark(0,-14.74f,-14.4f,-14.54f,-18.65f,1.14f,.64f);
        Mark(0,-3.72f,-65.25f,-3.23f,-68.1f,1.48f,.8f);
        Mark(0,-3.23f,-68.1f,-2.74f,-73.7f,1.59f,.65f);
        Mark(0,-3.3f,-72.96f,-6.06f,-73.36f,1.04f,.51f);
        Mark(0,-6.06f,-73.36f,-6.34f,-75.54f,.97f,.57f);
        Mark(0,-6.34f,-75.54f,-4.04f,-79.87f,1.24f,.67f);
        // The G03 path stops before the puzzle. The bilinear apron is clipped below.
        Mark(0,-5.4f,-94.4f,-4.6f,-96.2f,1.08f,.87f);
        Mark(0,-4.6f,-96.2f,-2.55f,-98.35f,1.14f,.92f);
        Mark(0,5.96f,-124.7f,5.95f,-133.71f,1.77f,.69f);
        // Tree bases in level0. The two seasonal copies share their XZ coordinates.
        Tree(-3.81f,-5.87f,2.12f); Tree(-7.71f,-5.24f,1.47f);
        Tree(-8.07f,-6.64f,1.64f); Tree(-7.91f,-8.21f,1.48f);
        Tree(-4.21f,-3.46f,1.88f); Tree(-6.74f,-6.67f,1.65f);
        Tree(.47f,-.55f,1.49f); Tree(5.38f,-7.11f,1.92f);
        Mark(1,-3.04f,-1.07f,-3.04f,-1.07f,.98f,.74f);
        Mark(3,-3.04f,-1.07f,-3.04f,-1.07f,.83f,1);
        // Feather the diagonal stone plinth into bare soil. Both eras retain it.
        Mark(0,-3.54f,-1.16f,-3.15f,-1.58f,.49f,.51f);
        Mark(0,-3.12f,-1.54f,-2.53f,-1.26f,.39f,.33f);
        Mark(3,-5.02f,-.6f,-1.79f,3.03f,.87f,.98f);
        Mark(3,1.28f,4.2f,4.47f,1.7f,1.01f,.86f);
        Mark(2,-4.16f,-.26f,-3.33f,.64f,.91f,.72f);
        Tree(2.26f,-7.12f,1.9f); Tree(-9.26f,-10.48f,2.25f);
        Tree(-13,-11.08f,3.01f); Tree(-9.69f,-14.88f,2.85f);
        Tree(-15.77f,-23.22f,2.03f); Tree(-12.65f,-23.35f,2.38f);
        Tree(-5.04f,-90.1f,2.36f); Tree(-8.67f,-129.74f,2.74f);
        Tree(-6.91f,-97.81f,2.35f); Tree(3.87f,-102.53f,2.65f);
        Tree(-12.25f,-101,2.5f); Tree(6.95f,-96.55f,2.63f);
        Tree(1.9f,-98,2.25f); Tree(-7.5f,-102.8f,2.6f);
        Tree(.2f,-103.3f,2.35f);
        // Moist pockets at the stair cheeks, banks and low island edges.
        Mark(2,-10.73f,-11.8f,-11.06f,-18.76f,2.26f,.96f);
        Mark(2,-10.96f,-19.1f,-15.82f,-20.09f,1.93f,.92f);
        Mark(2,-3.78f,-24,3.74f,-23.3f,1.85f,.76f);
        Mark(2,4.12f,-24,4.26f,-28.9f,2.27f,.88f);
        Mark(2,-7.09f,-65.13f,-1.11f,-65.83f,2.5f,.92f);
        Mark(2,-8.48f,-66.86f,-8.28f,-77.22f,2.36f,.84f);
        Mark(2,.57f,-67.52f,.98f,-77.37f,2.4f,.91f);
        Mark(2,-6.72f,-79.7f,-2.3f,-79.9f,1.8f,.84f);
        // Projected wall feet. Short lengths leave the moon gates clear.
        Mark(3,.97f,7.94f,3.78f,8.02f,1.03f,.98f);
        Mark(3,-.67f,9.42f,-.63f,4.28f,1.08f,.82f);
        Mark(3,5.38f,9.4f,5.36f,4.14f,1.36f,.91f);
        // G09_B camera rays intersect y=-.0914 at the diagonal gallery return.
        Mark(3,-7.09f,-2.99f,-5.02f,-.6f,.74f,1);
        Mark(3,-7.09f,-2.99f,-6.36f,-4.19f,.65f,1);
        Mark(2,-6.96f,-3.05f,-6.62f,-3.38f,.66f,.86f);
        Mark(0,-6.05f,-3.51f,-5.50f,-3.08f,.57f,.37f);
        Mark(3,-8.95f,-64.91f,-8.66f,-72.5f,1.2f,.78f);
        Mark(3,-5.21f,-74.5f,-1.04f,-74.5f,1.35f,.96f);
        Mark(3,-4.27f,-74.14f,-1.58f,-74.18f,.60f,.94f);
        Mark(3,-2.43f,-74.30f,-2.67f,-73.89f,.34f,.88f);
        Mark(3,-2.67f,-73.89f,-3.02f,-73.42f,.38f,.95f);
        Mark(3,-3.02f,-73.42f,-3.87f,-73.55f,.39f,.95f);
        Mark(3,-3.87f,-73.55f,-5.11f,-74.32f,.44f,.93f);
        Mark(2,-4.01f,-74.12f,-3.83f,-73.92f,.78f,.81f);
        Mark(3,-7.5f,-90.83f,-1.7f,-90.96f,1.35f,.9f);
        Mark(3,1.7f,-90.96f,6.78f,-91.2f,1.39f,.88f);
        Mark(3,-7.23f,-107.6f,3.48f,-107.6f,1.41f,.83f);
        Mark(3,1.79f,-131,4.05f,-131,1.59f,.87f);
        Mark(3,7.64f,-131,10.03f,-131,1.39f,.81f);
    }

    void Tree(float x,float z,float r)
    {
        Mark(1,x,z,x,z,r,.77f);
        Mark(1,x,z,x,z,.71f,1);
        Mark(3,x,z,x,z,.68f,.94f);
    }

    void Mark(int channel,float x0,float z0,float x1,float z1,float radius,float strength)
    {
        float dx=x1-x0,dz=z1-z0,inv=1/Mathf.Max(.0001f,dx*dx+dz*dz);
        int left=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(x0,x1)-radius-West)*Scale));
        int right=Mathf.Min(Width,Mathf.CeilToInt((Mathf.Max(x0,x1)+radius-West)*Scale));
        int bottom=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(z0,z1)-radius-South)*Scale));
        int top=Mathf.Min(Height,Mathf.CeilToInt((Mathf.Max(z0,z1)+radius-South)*Scale));
        for(int j=bottom;j<top;j++)
        for(int i=left;i<right;i++)
        {
            float px=West+(i+.5f)/Scale,pz=South+(j+.5f)/Scale;
            float x=px-x0,z=pz-z0;
            float t=Mathf.Clamp01((x*dx+z*dz)*inv);
            x-=dx*t; z-=dz*t;
            float falloff=Mathf.Clamp01(1-(x*x+z*z)/(radius*radius));
            // Keep 2.1 m of neutral turf plus one texel diagonal for bilinear filtering.
            if(pz<-95f && pz>-105f)
            {
                float sx=px+2.5f,sz=pz+99.86f;
                falloff*=Mathf.Clamp01((sx*sx+sz*sz-6.052f)*.30f);
            }
            byte value=(byte)(255*strength*falloff*falloff);
            int k=j*Width+i;
            Color32 c=pixels[k];
            if(channel==0 && c.r<value)c.r=value;
            if(channel==1 && c.g<value)c.g=value;
            if(channel==2 && c.b<value)c.b=value;
            if(channel==3 && c.a<value)c.a=value;
            pixels[k]=c;
        }
    }

    public Color Sample(Vector3 p)
    {
        int x=Mathf.FloorToInt((p.x-West)*Scale),z=Mathf.FloorToInt((p.z-South)*Scale);
        if(x<0 || x>=Width || z<0 || z>=Height)return Color.clear;
        return pixels[z*Width+x];
    }

    // One 4 KiB repeat tile shared by every material. The low bands are
    // periodic at the tile boundary. BA warp the grass grain, never the atlas.
    internal static Color32[] PatchPixels()
    {
        var pixels=new Color32[32*32];
        uint seed=90471;
        for(int i=0;i<pixels.Length;i++)
        {
            seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;
            pixels[i]=new Color32((byte)(seed>>24),(byte)(seed>>16),(byte)(seed>>8),(byte)seed);
        }
        for(int z=0;z<32;z++)
        for(int x=0;x<32;x++)
        {
            int k=z*32+x;
            Color32 c=pixels[k];
            // B and A are unmodified. Two smoothed octaves repeat over 18 m.
            for(int step=4;step>=2;step/=2)
            {
                int x0=x&-step,z0=z&-step,x1=(x0+step)&31,z1=(z0+step)&31;
                float u=(float)(x-x0)/step,v=(float)(z-z0)/step;
                if(step==2){x0^=16;x1^=16;}
                u=u*u*(3-2*u);v=v*v*(3-2*v);
                float a=Mathf.Lerp(pixels[z0*32+x0].b,pixels[z0*32+x1].b,u);
                float b=Mathf.Lerp(pixels[z1*32+x0].b,pixels[z1*32+x1].b,u);
                if(step==4)c.r=(byte)Mathf.Lerp(a,b,v);
                else c.g=(byte)(.67f*Mathf.Lerp(a,b,v)+.33f*c.g);
            }
            pixels[k]=c;
        }
        return pixels;
    }
    internal static Texture2D PatchTile()
    {
        var tex=new Texture2D(32,32,TextureFormat.RGBA32,false,true)
        {
            name="Garden | turf variation",hideFlags=HideFlags.DontSave,
            filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat
        };
        tex.SetPixels32(PatchPixels());
        tex.Apply(false,true);
        return tex;
    }
    // F court. Only touch the upload surface. Drift() still samples the unmodified planting map.
    static void CourtFloor(Texture2D tex)
    {
        if(tex.width!=160||tex.height!=640||Scale!=4||West!=-24||South!=-144)return;
        var surface=tex.GetRawTextureData<Color32>();
        void Touch(float x,float z,float ex,float ez,float radius,int wear,int shade,int damp,int contact)
        {
            float dx=ex-x,dz=ez-z,k=1f/Mathf.Max(.0001f,dx*dx+dz*dz),ir=1f/(radius*radius);
            int l=Mathf.FloorToInt((Mathf.Min(x,ex)-radius-West)*Scale);
            int b=Mathf.FloorToInt((Mathf.Min(z,ez)-radius-South)*Scale);
            int r=Mathf.CeilToInt((Mathf.Max(x,ex)+radius-West)*Scale);
            int t=Mathf.CeilToInt((Mathf.Max(z,ez)+radius-South)*Scale);
            for(int j=b;j<t;j++)
            for(int i=l;i<r;i++){
                float px=West+(i+.5f)/Scale,pz=South+(j+.5f)/Scale;
                float u=px+2.5f,v=pz+99.86f;
                if(u*u+v*v<6.052f)continue;
                u=px-x;v=pz-z;
                float w=Mathf.Clamp01((u*dx+v*dz)*k);
                u-=w*dx;v-=w*dz;
                float f=1-(u*u+v*v)*ir;
                if(f<=0)continue;
                f*=f;
                int idx=j*Width+i;
                Color32 s=surface[idx];
                if(s.r<wear*f)s.r=(byte)(wear*f);
                if(s.g<shade*f)s.g=(byte)(shade*f);
                if(s.b<damp*f)s.b=(byte)(damp*f);
                if(s.a<contact*f)s.a=(byte)(contact*f);
                surface[idx]=s;
            }
        }
        // Broken footfall. The contact is biased to one side of each stone.
        Touch(-5.78f,-94.56f,-5.44f,-94.64f,.37f,228,42,46,166);
        Touch(-5.06f,-94.36f,-4.86f,-94.87f,.51f,176,27,61,83);
        Touch(-5.34f,-94.93f,-4.97f,-94.79f,.34f,245,54,72,182);
        Touch(-5.83f,-95.17f,-5.41f,-95.93f,.52f,130,51,115,49);
        Touch(-5.32f,-95.74f,-4.97f,-95.56f,.40f,238,58,53,156);
        Touch(-4.66f,-96.04f,-4.33f,-95.96f,.38f,187,72,77,158);
        Touch(-4.21f,-96.83f,-3.92f,-96.56f,.42f,242,42,55,168);
        Touch(-3.55f,-96.72f,-3.13f,-96.49f,.37f,182,53,80,131);
        Touch(-3.29f,-97.59f,-3.04f,-97.33f,.49f,224,64,74,181);
        // Blade tips, the dark side of the standing rock, and small damp ground pockets.
        Touch(-3.23f,-95.93f,-2.56f,-96.42f,.68f,0,134,103,49);
        Touch(-2.16f,-96.72f,-1.38f,-97.30f,1.01f,0,158,125,71);
        Touch(-4.10f,-95.03f,-4.02f,-95.63f,.61f,0,184,132,114);
        Touch(-6.32f,-95.19f,-6.08f,-96.52f,.76f,0,179,163,98);
        Touch(-6.30f,-97.26f,-5.45f,-98.40f,.86f,0,154,134,71);
        Touch(-6.33f,-98.85f,-5.29f,-98.75f,.88f,0,186,163,246);
        Touch(-5.91f,-99.46f,-5.65f,-99.18f,.62f,0,150,116,209);
        Touch(-5.59f,-100.37f,-5.78f,-101.02f,.51f,0,138,114,191);
        Touch(-6.94f,-99.63f,-6.76f,-98.46f,.61f,0,177,169,160);
        Touch(-.61f,-95.04f,.45f,-95.46f,.56f,0,158,95,192);
        Touch(.29f,-98.88f,.09f,-100.02f,.75f,0,148,125,158);
        Touch(-.51f,-101.72f,-.04f,-102.04f,.67f,0,165,114,224);
        Touch(-.34f,-103.61f,.31f,-103.81f,.71f,0,185,103,154);
        Touch(-3.77f,-103.13f,-4.44f,-103.62f,.73f,0,177,179,205);
        Touch(1.32f,-97.09f,1.95f,-96.91f,.87f,0,175,149,218);
        Touch(-7.17f,-95.72f,-7.02f,-96.09f,.48f,0,138,102,152);
        Touch(-6.16f,-100.42f,-6.24f,-100.91f,.49f,0,122,97,179);
        Touch(1.02f,-95.24f,1.31f,-95.68f,.48f,0,148,133,174);
        Touch(1.60f,-95.48f,1.86f,-95.36f,.37f,0,116,78,146);
        // The original stone plinth only. Even the bilinear apron clears all ten light cones.
        void Seat(int i,int j,byte a){
            int index=j*Width+i;
            Color32 c=surface[index];
            if(c.a<a){c.a=a;surface[index]=c;}
        }
        Seat(84,175,71); Seat(85,175,151); Seat(86,175,132);
        Seat(84,176,133);Seat(85,176,248); Seat(86,176,239);Seat(87,176,111);
        Seat(85,177,171);Seat(86,177,155); Seat(87,177,84);
    }
    public Texture2D Upload()
    {
        var tex=new Texture2D(Width,Height,TextureFormat.RGBA32,false,true)
        {
            name="Garden | ground and understorey",hideFlags=HideFlags.DontSave,
            filterMode=FilterMode.Bilinear, wrapMode=TextureWrapMode.Clamp
        };
        tex.SetPixels32(pixels);
        CourtFloor(tex);
        tex.Apply(false,true);
        return tex;
    }
}
