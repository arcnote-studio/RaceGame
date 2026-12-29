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
    readonly float first,second;
    public CrystalEcho(GameObject owner,AudioClip motor,bool harbour=false)
    {
        first=harbour?.061f:.103f;
        second=harbour?.142f:.231f;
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

    public void Step(float amount,AudioSource motor,float fx)
    {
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
            if (fx<=0) { tap.clip=null; continue; }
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
        depth=0;
        engine.Stop();
        foreach(var tap in walls)
        {
            tap.clip=null;
            tap.near.Stop();
            tap.far.Stop();
        }
    }
}
