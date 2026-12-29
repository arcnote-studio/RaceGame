using UnityEngine;

// Webと端末で共通の初期反射。発音数は種類ごとに近い壁と遠い壁の2音まで。
sealed class CrystalEcho
{
    sealed class Reflection
    {
        internal readonly AudioSource near, far;
        internal AudioClip clip;
        internal float gain, pitch, start;
        internal bool sent;

        public Reflection(GameObject owner)
        {
            near=owner.AddComponent<AudioSource>();
            far=owner.AddComponent<AudioSource>();
            near.playOnAwake=far.playOnAwake=false;
            near.panStereo=-.36f;
            far.panStereo=.41f;
        }

        internal void Play(AudioSource source,float rate)
        {
            source.clip=clip;
            source.pitch=pitch*rate;
            source.Play();
        }
    }

    readonly Reflection[] walls;
    readonly AudioSource engine;
    float depth;
    readonly float first,second,openDepth,coveredDepth;
    readonly int course;
    float room;

    public CrystalEcho(GameObject owner,AudioClip motor,int course)
    {
        this.course=course;
        // 反射の到達時間、開けた区間と壁に囲まれた区間の強さ。
        (first,second,openDepth,coveredDepth)=course switch {
            Track.Prism => (.103f,.231f,0f,1f),
            Track.CaveId => (.092f,.208f,.46f,.72f),
            Track.AbyssId => (.045f,.114f,.20f,.53f),
            Track.NeonBayId or Track.HighriseId or Track.Dragon => (.061f,.142f,.27f,.73f),
            Track.JadeRiftId or Track.Split or Track.Dam or Track.Glacier or Track.Dunes => (.085f,.19f,.13f,.62f),
            Track.FoundryId or Track.Port or Track.Caldera => (.063f,.146f,.17f,.65f),
            Track.Night => (.054f,.128f,.035f,.64f),
            Track.Infinity => (.049f,.118f,0f,.40f),
            _ => (.051f,.132f,0f,.58f)
        };
        walls=new[]{new Reflection(owner),new Reflection(owner),new Reflection(owner)};
        engine=owner.AddComponent<AudioSource>();
        engine.playOnAwake=false;
        engine.loop=true;
        engine.clip=motor;
    }

    public void Shot(AudioClip clip,float level,float pitch=1) => Send(walls[0],clip,level,pitch);
    public void Impact(AudioClip clip,float level) => Send(walls[1],clip,level,1);
    public void Boost(AudioClip clip,float pitch,float level) => Send(walls[2],clip,level,pitch);

    void Send(Reflection tap,AudioClip clip,float level,float pitch)
    {
        if(depth<=0 || level<=0 || clip==null) return;
        // 機銃の全弾を複製せず、連続した音はひとまとまりの残響にする。
        if(tap.clip!=null && level<=tap.gain) return;
        tap.clip=clip;
        tap.start=Time.time;
        tap.gain=level;
        tap.pitch=pitch;
        tap.sent=false;
    }

    float Enclosure(HoverShip ship)
    {
        if(course==Track.Prism) return PrismCavern.Depth(ship);
        var track=ship.track;
        float s=ship.Progress;
        bool covered=track.InTube(s);
        if(course==Track.Night)
        {
            s=track.Wrap(s);
            covered=ship.Y<Track.Hangar.Divide && Track.RoofAt(s,out var roof) && s>=roof.start && s<roof.end;
        }
        room=Mathf.Lerp(room,covered ? coveredDepth : openDepth,1-Mathf.Exp(-6*Time.deltaTime));
        return room<.002f ? 0 : room;
    }

    public void Step(HoverShip ship,AudioSource motor,float fx)
    {
        float amount=ship!=null && fx>0 ? Enclosure(ship) : 0;
        if(amount<=0)
        {
            if(depth>0) Stop();
            return;
        }
        depth=amount;
        engine.volume=motor.volume*depth*.32f;
        engine.pitch=motor.pitch*.963f;
        if(!engine.isPlaying) engine.Play();
        foreach(var tap in walls)
        {
            tap.near.volume=tap.gain*fx*depth*.31f;
            tap.far.volume=tap.gain*fx*depth*.15f;
            if(tap.clip==null) continue;
            float age=Time.time-tap.start;
            if(age>=first && !tap.sent)
            {
                tap.Play(tap.near,.986f);
                tap.sent=true;
            }
            if(age>=second)
            {
                tap.Play(tap.far,.957f);
                tap.clip=null;
            }
        }
    }

    public void Stop()
    {
        room=depth=0;
        engine.Stop();
        foreach(var tap in walls)
        {
            tap.clip=null;
            tap.near.Stop();
            tap.far.Stop();
        }
    }
}
