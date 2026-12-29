using UnityEngine;
using static LandscapeBatch;

sealed partial class ExpansionScenery
{
    readonly LandscapeBatch harbour;
    readonly ScenicLights harbourGlow;
    const float Tide=-64f;
    static readonly Color32[] Tubes = {
        new(255,65,42,Sign),new(255,78,151,Sign),new(39,238,197,Sign),
        new(255,161,38,Sign),new(255,98,57,Sign),new(95,203,255,Sign)
    };
    static readonly float[] SignRows={1,.681f,.363f,0};

    static LandscapeBatch HarbourMaterial(Transform parent)
    {
        var m=RaceArt.CourseMaterial("Harbour");
        m.SetTexture("_Walls",Resources.Load<Texture2D>("HarbourFronts"));
        m.SetTexture("_Signs",Resources.Load<Texture2D>("HarbourSigns"));
        m.SetTexture("_Type",Resources.Load<Texture2D>("HarbourType"));
        return new LandscapeBatch(m,parent);
    }

    // UVと材質を四面の頂点に持たせ、棟ごとにマテリアルを増やさない。
    void Panel(Vector3 p,Vector3 x,float h,Color32 tint,byte kind,float left,float bottom,float right,float top,bool mirror=true)
    {
        // 近景の外壁とネオンだけ水面下に反転。元の区画に同梱するので描画回数は増えない。
        if(mirror)
        {
            Vector3 reflected=p;
            reflected.y=2*Tide-p.y;
            Panel(reflected,x,-h,tint,kind,left+2,bottom,right+2,top,false);
        }
        Vector3 y=U*h*.5f;
        tint.a=kind;
        int n=harbour.uvs.Count;
        harbour.Face(p-x-y,p-x+y,p+x+y,p+x-y,tint);
        harbour.uvs[n]=new(left,bottom);
        harbour.uvs[n+1]=new(left,top);
        harbour.uvs[n+2]=new(right,top);
        harbour.uvs[n+3]=new(right,bottom);
    }

    void HighRise(Vector3 v,Quaternion q,float width,float height,int style,bool distant)
    {
        var tint=Tubes[random.Next(Tubes.Length)];
        float half=width*.5f;
        float crown=style==1 || style==3?.17f:.072f;
        float h=height*(1-crown);
        int sections=distant?1:2;
        for(int section=0;section<sections;section++)
        {
            float rise=section==0?h:height-h;
            float baseY=section==0?0:h;
            float radius=section==0?half:half*.72f;
            for(int i=0;i<4;i++)
            {
                var rot=q*Quaternion.Euler(0,90*i,0);
                var p=v+rot*F*radius+U*baseY;
                float offset=(i%2)*.47f+style*.17f;
                Panel(p+U*(rise*.5f),rot*R*radius,rise,tint,0,style*.25f+.005f,offset,
                    style*.25f+.244f,offset+rise/(distant?162:118),!distant);
                if(!distant)
                {
                    var ledge=p+rot*R*radius;
                    Beam(ledge,ledge+U*rise,2.7f,dark);
                    if(style==1) Beam(p,p+U*rise,1.45f,steel);
                    if(style==2 && i%2==0)
                    {
                        for(float y=16;y<rise-7;y+=24)
                        {
                            var balcony=p+U*y+rot*F*2;
                            Box(balcony,rot,radius*1.37f,2,5,steel);
                            Box(balcony+U*3+rot*F*2,rot,radius*1.37f,4,1,dark);
                        }
                    }
                }
            }
            float size=radius*2+2;
            Box(v+(baseY+rise)*U,q,size,4,size,dark);
            if(!distant || style==3) Box(v+(baseY+rise-3)*U,q,size,1.6f,size,tint);
        }
        if(distant) return;
        var roof=v+height*U;
        Box(roof+U*4,q,width*.31f,11,width*.41f,dark);
        if(style==1 || style==3)
        {
            Beam(roof,roof+U*44,2,steel);
            Box(roof+U*44,q,3,4,3,scarlet);
            harbourGlow.Light(roof+U*47,scarlet,25);
        }
        else
        {
            Cone(roof+U*9,width*.18f,width*.18f,16,steel);
            Cone(roof+U*25,width*.2f,0,6,dark);
        }
    }

    void NeonPanel(Vector3 p,Vector3 axis,float width,float height,Color32 tint,int motif)
    {
        int col=motif%4,row=motif/4;
        if(width>42)
        {
            var corner=p+axis*((motif%2==0?.45f:-.45f)*width)+U*(height*.38f);
            harbourGlow.Light(corner,tint,Mathf.Min(50,width*.76f));
        }
        Panel(p,axis*width*.5f,height,tint,85,.25f*col+.003f,SignRows[row+1]+.004f,
            .25f*(col+1)-.003f,SignRows[row]-.004f);
    }

    void HarbourBlock(Vector3 v,Quaternion q,int side,int i,float altitude,float space)
    {
        int seq=2*i+(side==1?1:0);
        int tile=i==2 && side==-1?0:i==3 && side==1?2:(seq*7+i/3+5)%12;
        int style=(seq+i/4)%4;
        float width=Mathf.Min(space*1.04f,Pick(79,104));
        var tint=Tubes[(i+(side==1?2:0))%Tubes.Length];
        float y=altitude+Pick(-18,59);
        float height=Mathf.Max(y-ground+91,Pick(205,536));
        HighRise(v,q,width,height,style,false);
        Box(v+U*8,q,width+13,22,width+13,dark);
        Box(v+U*19,q,width+14,2,width+14,tint);
        // 海沿いのガラス張りの商業階。発光ラインの下に奥行きのある窓を作る。
        var retail=v+U*9.5f-q*R*(side*(width*.5f+6.65f));
        Panel(retail,-(q*F)*side*(width*.5f+5.5f),14,tint,0,.506f,.13f,.737f,.29f);
        harbourGlow.Light(retail-q*R*side*3+U*9,tint,40);

        // 看板は進入時に正面、通過時に厚みと支持材が見える。別区間に面する時も飛行幅を確保する。
        var r=q*R;
        var f=q*F;
        // 手前の建物で正面が隠れても、通過時にコース側の絵看板が見えるよう左右交互に置く。
        if(seq%3==2 && width>54)
        {
            float span=width*.68f;
            float level=Mathf.Clamp(altitude-ground+(side<0?7:-11),span*.68f+22,height*.82f-span*.67f);
            var wall=v-r*side*(width*.5f+7)+U*level;
            if(track.DistanceToTrackXZ(wall)>117)
            {
                int motif=i==1?0:i==2?2:(tile+3+i/3)%12;
                Box(wall,q,3,span*1.29f+3,span+3,dark);
                NeonPanel(wall-r*side*1.6f,-f*side,span,span*1.29f,tint,motif);
            }
        }
        var anchor=v-f*(width*.5f+4)+U*(y-ground);
        float w=Mathf.Min(69,width*.81f);
        float h=w*(tile>=8?1.31f:1.24f);
        var center=anchor-r*side*width*.08f;
        if(track.DistanceToTrackXZ(center)<113+w*.5f) return;
        Box(center,q,w+3,h+3,6,dark);
        if(seq%3!=1 || i<4)
        {
            NeonPanel(center-f*3.2f,r,w,h,tint,tile);
        }
        else
        {
            // 一部の商業ビルは異なる店舗のネオンを上下に並べる。
            int other=(tile+5)%12;
            float each=w*.43f;
            for(int j=0;j<2;j++)
            {
                int cell=j==0?tile:other;
                NeonPanel(center-f*3.2f+U*(j==1?.25f:-.25f)*h,r,each,h*.46f,tint,cell);
            }
        }
        float breadth=Mathf.Clamp(width*.23f,14,21);
        float tall=breadth*4.77f;
        var sign=center-r*side*(w*.5f+breadth*.68f)-f*5+U*(seq%2==0?9:-15);
        if(track.DistanceToTrackXZ(sign)<107+breadth*.52f) return;
        Box(sign,q,breadth+2,tall+3,5,dark);
        Panel(sign-f*2.6f,r*breadth*.5f,tall,tint,192,(tile+.01f)/12,.017f,(tile+.99f)/12,.983f);
        for(int k=-1;k<=1;k+=2)
        {
            var edge=sign+r*(k*(breadth*.5f+1))-f*2.8f;
            Beam(edge-U*tall*.5f,edge+U*tall*.5f,1.19f,tint);
            var bracket=sign+k*U*tall*.43f+f*2;
            Beam(bracket,bracket+r*side*32+f*9,2.1f,steel);
        }
    }
}
