using UnityEngine;

// 道沿いと浮島の植生。幹を共有する向きの違う枝を区画ごとにまとめて描く。
sealed class Grove
{
    readonly LandscapeBatch leaves;
    readonly bool palms;
    int index;

    public Grove(Transform parent,int course)
    {
        var mat=RaceArt.Own(new Material(Resources.Load<Shader>("Foliage")));
        palms=course==Track.Coral;
        mat.mainTexture=Resources.Load<Texture2D>(palms?"PalmCrown":"SpringCrown");
        mat.SetFloat("_Route",course);
        leaves=new LandscapeBatch(mat,parent);
    }

    public void Plant(Vector3 basePoint, float height)
    {
        var q=Quaternion.Euler(0,137.51f*index,0);
        var top=basePoint+Vector3.up*height;
        var color=new Color32(255,(byte)(168+index*37%88),(byte)(198+index*13%57),255);
        int spans=palms?2:3;
        for(int j=0;j<spans;j++)
        {
            var side=q*Vector3.right*(height*(palms?.35f:.71f));
            var spread=q*Vector3.forward*(height*.051f);
            var head=top+spread-Vector3.up*(j*.046f*height);
            // 根元の位置をそれぞれの原画の幹に合わせる。
            var offset=side*(palms?.322f:.064f);
            leaves.Face(basePoint-side+offset,head-side+offset,head+side+offset,basePoint+side+offset,color);
            q*=Quaternion.Euler(0,180f/spans,0);
        }
        if(++index%64==0) Flush();
    }

    public void Flush()=>leaves.Flush("Tree canopy");
}
