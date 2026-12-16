using UnityEngine;

// 近くで見た寸法と命中半径を同じ倍率で広げる。大きいほど高得点。
public partial class TargetField
{
    static readonly float[] Scales={1,1.48f,2.08f};
    static readonly Color[] Gems={new(.025f,.92f,1),new(1,.064f,.38f),new(1,.61f,.012f)};
    static readonly float[] WallAngles={0,40,120,-72,85,180,-28,64,-150,4,180,65};
    readonly Mesh[] cuts=new Mesh[3];
    readonly Material[] skins=new Material[3];
    Material goldMarker;
    Mesh boxMesh;
    readonly bool[] shard=new bool[DebrisCount];
    readonly MeshFilter[] shardMeshes=new MeshFilter[DebrisCount];
    readonly MeshRenderer[] shardMaterials=new MeshRenderer[DebrisCount];

    Material GemMaterial(int cut)
    {
        if(skins[cut]==null)
        {
            var skin=RaceArt.Own(new Material(Resources.Load<Shader>("RaceGem")));
            skin.SetColor("_Gem",Gems[cut]);
            skins[cut]=skin;
        }
        return skins[cut];
    }

    static void PlaceSpecial(AirTarget t,Track track,int pair,int side,float s)
    {
        int tier=0;
        if(track.CourseId==Track.Prism)
        {
            // 同じ距離に大小を並べる。600点が出る側はセットごとに入れ替える。
            bool premium=side==(pair%4<2?1:-1);
            tier=premium?(pair%2==0?2:1):0;
            t.gem=true;
            t.scale=Scales[tier];
            var pos=track.Bounds2D(s);
            t.basePos=track.Point(s,side*pos.x*(tier==2?.54f:.39f),side*(pair%2==0?16:-16));
        }
        else if(track.CourseId==Track.Infinity)
        {
            // 機体が張り付く半径48.46mから少し浮かせ、真正面の照準で狙える位置に置く。
            float a=(WallAngles[pair]+(side>0?0:148))*Mathf.Deg2Rad;
            track.Frame(s,out var center,out _,out var r,out var u);
            t.up=r*Mathf.Sin(a)-u*Mathf.Cos(a);
            t.basePos=center+t.up*44.9f;
            t.sway=.45f;
            tier=side<0 && pair%3==0?2:0;
            t.scale=tier>0?1.2f:.93f;
        }
        else if(track.ForkAt(s,out var fork))
        {
            // 最初の分岐は左の連続リングと右の密集した的（左1個 / 右5個）の選択。
            bool extra=!fork.vertical && side==fork.FastSide && pair%2!=0;
            if(extra) side=-side;
            var p=fork.Offset(side);
            bool rich=side!=fork.FastSide;
            int turn=pair%2==0?1:-1;
            if(fork.vertical) p.x=turn*32+(rich?0:66);
            else p.y=extra?34:turn*19+(rich?0:48);
            t.basePos=track.Point(s,p.x,p.y);
            t.branch=track.Branch(s,p.x,p.y);
            if(rich && fork.vertical) { tier=2; t.scale=1.42f; }
        }
        t.points=Points*(1+tier);
        t.hp=t.maxHp=MaxHp+.45f*tier;
        t.radius=HitRadius*Mathf.Max(1,t.scale);
    }

    // 水色は両錐、紅色は面取り、金色は大きな王冠型。面ごとに反射を変える。
    static Mesh Cut(int kind)
    {
        int sides=kind==0?5:kind==1?6:8;
        var m=new AeroMesh();
        Vector3 V(int i,float r,float h,float skew=0)
        {
            float a=(i+skew)*Mathf.PI*2/sides;
            return new Vector3(r*Mathf.Cos(a),h,r*Mathf.Sin(a));
        }
        for(int i=0;i<sides;i++)
        {
            var a=V(i,5,kind==2?.85f:0);
            var b=V(i+1,5,kind==2?.85f:0);
            var p=V(i,kind==0?.18f:kind==1?2.9f:3.65f,kind==0?6.1f:4.6f,.5f);
            var q=V(i+1,kind==0?.18f:kind==1?2.9f:3.65f,kind==0?6.1f:4.6f,.5f);
            var tip=Vector3.down*(kind==2?6:5.5f);
            m.Face(AeroMesh.Steel,a,b,tip,tip);
            m.Face(AeroMesh.Pearl,a,p,b,b);
            m.Face(AeroMesh.Ivory,b,p,q,q);
            m.Face(AeroMesh.White,p,Vector3.up*6.1f,q,q);
            m.Face(AeroMesh.Gold,a*1.02f,b*1.02f,b*1.02f+Vector3.up*.28f,a*1.02f+Vector3.up*.28f);
        }
        return m.Bake("Crystal "+(kind+1));
    }
}
