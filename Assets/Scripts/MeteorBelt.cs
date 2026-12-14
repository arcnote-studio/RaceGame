using UnityEngine;

// 走路の上下をうねる小惑星帯。遠景は区画単位で描画し、弾ける岩だけを独立させる。
static class MeteorBelt
{
    public static void Build(Track track,Transform parent)
    {
        var stone=RaceArt.Own(new Material(Resources.Load<Shader>("MeteorStone")));
        stone.mainTexture=Resources.Load<Texture2D>("JadeGneiss");
        var hot=RaceArt.Own(new Material(stone));
        hot.SetFloat("_Hot",1);
        var rng=new System.Random(6189);
        float Range(float a,float b) => Mathf.Lerp(a,b,(float)rng.NextDouble());
        Quaternion Tilt() => Quaternion.Euler(Range(0,360),Range(0,360),Range(0,360));

        foreach(var rock in track.Meteors)
        {
            var piece=new MeshBuilder();
            Boulder(piece,Vector3.zero,Vector3.one*rock.radius,Range(0,99),3);
            rock.body=AeroMesh.Put(parent,RaceArt.Own(piece.ToMesh("Live meteor")),hot).transform;
            rock.body.SetPositionAndRotation(rock.center,Tilt());
        }

        const int sectors=42;
        float period=track.Length/sectors;
        for(int i=0;i<sectors;i++)
        {
            var mesh=new MeshBuilder();
            float s=period*(i+.52f);
            int side=i%2==0?-1:1;
            float phase=s*2*Mathf.PI/track.Length;
            // 破砕された母岩と、それに沿って帯状に散らばる小さな破片。
            float height=270*Mathf.Sin(phase*5+.7f);
            float width=Range(372,570);
            for(int j=0;j<27;j++)
            {
                float rad=j==0 ? Range(82,155) : j<5 ? Range(21,55) : Range(3,19);
                float outwards=j==0?width:Mathf.Max(rad+195,width+Range(-288,187));
                float z=j==0?s:s+Range(-370,365);
                var p=track.Point(z,side*outwards,height+Range(-102,107)+(z-s)*.27f);
                if(track.DistanceToTrackXZ(p)<182+rad*1.36f) continue;
                Boulder(mesh,p,new Vector3(Range(.72f,1.12f),Range(.56f,1.05f),1.06f)*rad,
                    Range(0,99),j==0?3:j<5?2:1);
            }
            // 一部は頭上や眼下すれすれに。正面に大きな塊を置かず、近景の視差で速度を伝える。
            for(int j=0;j<8;j++)
            {
                float rad=Range(4,24);
                var p=track.Point(s+Range(-248,248),Range(-155,155),side*Range(164,233));
                Boulder(mesh,p,Vector3.one*rad,Range(0,99),1);
            }
            AeroMesh.Put(parent,RaceArt.Own(mesh.ToMesh("Asteroid stream")),stone);
        }
    }

    // 球面上で面を細分化し、頂点の向きから起伏を作る。隣り合う面の辺はぴったり合う。
    static void Boulder(MeshBuilder mesh,Vector3 center,Vector3 radii,float seed,int level)
    {
        var spin=Quaternion.Euler(seed*29,seed*67,seed*113);
        Vector3 Surface(Vector3 v)
        {
            float ridge=.063f*Mathf.Sin(5*v.y+seed+2*v.x)*Mathf.Cos(v.z*6-seed)
                +.055f*Mathf.Sin(8*v.x-4*v.z+seed)+.035f*Mathf.Sin(19*v.z+7*v.y+seed);
            float crater=Mathf.Max(0,1-(v-new Vector3(.6f,0,-.8f)).sqrMagnitude*6);
            return spin*Vector3.Scale(v,radii)*(1+ridge-.135f*crater);
        }
        void Add(Vector3 p,Vector3 normal)
        {
            mesh.tris.Add(mesh.verts.Count);
            mesh.verts.Add(center+p);
            mesh.normals.Add(Vector3.Lerp(normal,p.normalized,.37f).normalized);
        }
        void Triangle(Vector3 a,Vector3 b,Vector3 c,int depth)
        {
            if(depth>0)
            {
                var ab=(a+b).normalized; var bc=(b+c).normalized; var ca=(c+a).normalized;
                Triangle(a,ab,ca,depth-1); Triangle(ab,b,bc,depth-1);
                Triangle(ca,bc,c,depth-1); Triangle(ab,bc,ca,depth-1);
                return;
            }
            var x=Surface(a); var y=Surface(b); var z=Surface(c);
            var n=Vector3.Cross(y-x,z-x).normalized;
            Add(x,n); Add(y,n); Add(z,n);
        }
        for(int x=-1;x<=1;x+=2)
        for(int y=-1;y<=1;y+=2)
        for(int z=-1;z<=1;z+=2)
        {
            var a=Vector3.right*x; var b=Vector3.up*y; var c=Vector3.forward*z;
            if(x*y*z>0) Triangle(a,b,c,level);
            else Triangle(b,a,c,level);
        }
    }
}
