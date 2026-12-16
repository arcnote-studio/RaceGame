using UnityEngine;

// 効果音は Tools/FlightEffects.py で事前制作。声やBGMとは別に扱う。
public class SoundFx : MonoBehaviour
{
    public GameBootstrap game;

    AudioClip crashClip, repairClip, beamStart, beamLoop, titleHit;
    AudioClip[] rapid;
    AudioSource engine, wind, boost, skid, oneShot;
    AudioClip hitClip, beepLow, beepHigh, lapClip, driftBoostClip;
    int lastHits, lastDriftBoosts, lastCount = -1, lastLap;
    AudioSource radio, music;
    AudioClip[] signals;
    AudioClip raceMusic, afterglow, select, confirm;
    AudioClip titleMusic, selectionMusic, optionsMusic;
    RaceHUD hud;
    AudioSource menu, screenMusic;
    bool racing;
    AudioClip secondLap, finalLap, finish;
    float duckUntil;

    // Web 版でも音声、曲、効果音、環境音を別々の音量で扱う。
    public static readonly string[] Channels = { "音楽", "アナウンス", "効果音", "エンジン" };
    readonly int[] level = new int[4];
    float MusicGain => .65f * level[0] / 4;
    float VoiceGain => .76f * level[1] / 4;
    float FxGain => .81f * level[2] / 4;
    float AmbienceGain => .85f * level[3] / 4;
    public int Level(int channel) => level[channel];

    // リスナー全体の Pause とブラウザ側の再開を二重に使わない。
    // 長い音の位置はゲーム内の時計から復元し、短い効果音は持ち越さない。
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int RG_AudioStatus();
#endif
    public bool Blocked { get; private set; }
    bool loopsPlaying;
    float musicEpoch, sampleUntil;
    string message;
    public bool Previewing => Time.unscaledTime<sampleUntil;
    public string SampleMessage => Blocked ? "音が止まったら「音を戻す」を押してね" :
        Time.unscaledTime < sampleUntil ? message : "音量を選ぶと自動で保存します。";

    public bool PollInterruption()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        int state = RG_AudioStatus();
        bool stopped = (state & 2) != 0;
        Blocked = (state & 1) != 0;
        if (stopped) game.Interrupt();
        return stopped;
#else
        return false;
#endif
    }

    public void Silence()
    {
        loopsPlaying = false;
        engine.Stop(); wind.Stop(); boost.Stop(); skid.Stop();
        music.Stop(); radio.Stop(); oneShot.Stop(); thrust.Stop(); gunSrc.Stop(); contact.Stop(); lockTone.Stop();
        StopScreenMusic();
        // ポーズ中はゲーム内の時計も止まるので、次の耐久警告までの間隔を保つ。
        ClearWarnings(keepHullTimer:game.Paused);
        shotUntil=ignitionUntil=0;
        lockUntil=0;
        hitDuckUntil=0;
        impactMix=0;
        blastUntil=0;
        StopSample();
        duckUntil = 0;
    }

    // レース曲の再開位置は、ポーズ中に開くオプションの音楽と分けて保持する。
    void PlayMusic(AudioClip clip, bool loop, float volume=0)
    {
        music.Stop();
        music.clip=clip;
        music.loop=loop;
        musicEpoch=Time.time;
        music.volume=volume;
        music.Play();
    }

    void StopScreenMusic()
    {
        if (screenMusic.clip==null) return;
        screenMusic.Stop();
        screenMusic.clip=null;
        screenMusic.volume=0;
    }

    void UpdateScreenMusic()
    {
        // オプションの音量試聴中は、試聴する曲だけを鳴らす。
        if (MusicGain==0 || menu.clip==raceMusic)
        {
            screenMusic.volume=0;
            return;
        }
        bool options=hud.ShowingOptions, title=hud.UsesTitleMusic;
        var wanted=options ? (optionsMusic ??= Read("Transit")) :
            title ? (titleMusic ??= Read("Ignite")) : (selectionMusic ??= Read("GridRush"));
        float dt=Time.unscaledDeltaTime;
        if (screenMusic.clip!=wanted)
        {
            screenMusic.volume=Mathf.MoveTowards(screenMusic.volume,0,dt*2.6f);
            if (screenMusic.volume>0) return;
            screenMusic.Stop();
            screenMusic.clip=wanted;
            screenMusic.Play();
        }
        float gain=MusicGain*(options ? .52f : title ? .68f : .64f);
        if (sampleUntil>0 && menu.clip!=null) gain*=PlayingDemo>=0 ? .08f : .18f;
        screenMusic.volume=Mathf.MoveTowards(screenMusic.volume,gain,dt*1.65f);
    }

    void ResumeLoops()
    {
        if (loopsPlaying) return;
        loopsPlaying = true;
        engine.Play(); wind.Play(); boost.Play(); skid.Play();
        if (music.clip == null) return;
        float at = Mathf.Max(0,Time.time-musicEpoch);
        if (!music.loop && at >= music.clip.length) return;
        music.time = Mathf.Repeat(at,music.clip.length);
        music.Play();
    }

    public void StopSample()
    {
        menu.Stop();
        menu.clip = null;
        sampleUntil = 0;
        PlayingDemo = -1;
    }

    // 試聴は実戦用クリップと音量を共有。連射だけは12発分を事前に合成してフレーム落ちを避ける。
    public readonly struct Demo
    {
        public readonly string label;
        public readonly AudioClip clip;
        public readonly float volume;
        public readonly bool ambient;
        public Demo(string text, AudioClip audio, float scale, bool engineSound=false)
        {
            label=text; clip=audio; volume=scale; ambient=engineSound;
        }
    }
    public static readonly string[] Groups = { "命中・爆発", "射撃", "警告・回復", "飛行", "操作・合図" };
    public Demo[][] Demos { get; private set; }
    public int PlayingDemo { get; private set; } = -1;
    void SetDemos()
    {
        var weapons = new Demo[ShipSpec.All.Length];
        for (int i=0;i<weapons.Length;i++)
        {
            var spec=ShipSpec.All[i];
            weapons[i]=new Demo(spec.name+"　"+spec.Weapon.label,
                spec.Weapon==WeaponSpec.Rapid ? Read("RapidBurst") : shots[i],.59f);
        }
        Demos = new[] {
            new Demo[] {
                new("的に命中",targetHitClip,.86f), new("的を破壊",breakClip,.82f), new("自機の被弾",hitClip,.63f),
                new("機体に命中",shipHitClip,.97f), new("機体を撃墜",explodeClip,1), new("障害物に衝突",crashClip,.78f)
            },
            weapons,
            new Demo[] {
                new("後方から接近",rear.clip,.68f), new("耐久低下",hullLowClip,.68f), new("銃の過熱",gunHotClip,.68f), new("エネルギー過熱",boostHotClip,.68f),
                new("ロック成功",lockTone.clip,.84f), new("発射不可",dryClip,.30f), new("耐久回復",repairClip,.4f), new("エネルギー回復",readyClip,.56f)
            },
            new Demo[] {
                new("ブースト",burnClip,.84f), new("リング通過",gateClip,.94f), new("ドリフト加速",driftBoostClip,.6f), new("滝を通過",sprayClip,.8f),
                new("巡航",engine.clip,.32f,true), new("風切り音",wind.clip,.26f,true), new("噴射中",boost.clip,.42f,true), new("逆噴射",skid.clip,.26f,true)
            },
            new Demo[] {
                new("タイトル",titleHit,.85f), new("選択",select,.32f), new("決定",confirm,.32f), new("カウント",beepLow,.24f),
                new("スタート",beepHigh,.24f), new("チェックポイント",cpClip,.50f), new("周回",lapClip,.24f)
            }
        };
    }

    public void TitleImpact()
    {
        if (Blocked || FxGain<=0) return;
        menu.clip=titleHit;
        menu.pitch=1;
        menu.volume=FxGain*.85f;
        menu.Play();
    }

    public void PreviewEffect(int group, int id)
    {
        StopSample();
        Demo d=Demos[group][id];
        float gain=d.ambient ? AmbienceGain : FxGain;
        sampleUntil=Time.unscaledTime+Mathf.Max(1.3f,d.clip.length+.12f);
        message=gain>0 ? d.label : (d.ambient ? "エンジン" : "効果音")+"の音量がオフです";
        if (gain<=0 || Blocked) return;
        PlayingDemo=id;
        // 短い命中音の先頭がBGMに埋もれないよう、鳴らす直前に音楽を下げる。
        screenMusic.volume=Mathf.Min(screenMusic.volume,MusicGain*.04f);
        menu.clip=d.clip;
        menu.pitch=1;
        menu.volume=gain*d.volume;
        menu.Play();
        if (d.clip==beamLoop) menu.PlayOneShot(beamStart,.84f);
    }

    public void RestoreAudio()
    {
        Silence();
        int channel = System.Array.FindIndex(level, value => value > 0);
        if (channel >= 0) Sample(channel);
        else
        {
            sampleUntil = Time.unscaledTime+3;
            message = "音がすべてオフです。音量をえらんでね。";
        }
    }

    void Sample(int channel)
    {
        StopSample();
        int value = level[channel];
        message = Channels[channel] + (value == 0 ? "　なし" : "   "+(25*value)+"%");
        sampleUntil = Time.unscaledTime+1.8f;
        if (value == 0 || Blocked) return;
        if (channel==0) screenMusic.volume=0;
        menu.clip = channel==0 ? raceMusic : channel==1 ? signals[0] : channel==2 ? Demos[1][game.selected].clip : engine.clip;
        menu.pitch = channel==3 ? 1.12f : 1;
        menu.volume = channel==0 ? MusicGain*.54f : channel==1 ? VoiceGain :
            channel==2 ? FxGain*.59f : AmbienceGain*.36f;
        menu.Play();
    }

    public void SetLevel(int channel, int steps)
    {
        level[channel] = Mathf.Clamp(steps, 0, 4);
        PlayerPrefs.SetInt("volume." + channel, level[channel]);
        PlayerPrefs.Save();
        if (level[0] == 0) music.volume = screenMusic.volume = 0;
        radio.volume = VoiceGain;
        contact.volume = oneShot.volume = gunSrc.volume = thrust.volume = FxGain;
        lockTone.volume = LockVolume;
        warning.volume = WarningGain;
        if (FxGain<=0) ClearWarnings();
        if (level[3] == 0) engine.volume = wind.volume = skid.volume = boost.volume = 0;
        Sample(channel);
    }

    public void Click(bool accept = false)
    {
        StopSample();
        if (Blocked || FxGain <= 0) return;
        menu.pitch = 1;
        menu.volume = FxGain*.32f;
        menu.clip = accept ? confirm : select;
        menu.Play();
    }
    static AudioClip Read(string cue) => Resources.Load<AudioClip>("RaceAudio/" + cue);

    void Call(AudioClip clip)
    {
        if (VoiceGain <= 0) return;
        radio.clip = clip;
        radio.Play();
        duckUntil = Time.time + clip.length;
    }
    bool wasBoosting, wasHot;
    float thrustMix, shotUntil, ignitionUntil;
    int lastGate, lastWaterLap;
    AudioSource thrust;
    AudioClip burnClip, sprayClip;
    AudioSource gunSrc, contact, lockTone;
    float lockUntil;
    float LockVolume => FxGain*.84f;
    // GO と三連音が重なる瞬間は両方に同じ余裕を持たせ、音の強弱の比を保つ。
    const float SharedHeadroom=.76f;
    float RaceLockVolume => LockVolume*(1-.33f*impactMix)*(Time.time<duckUntil ? SharedHeadroom : 1);
    float hitDuckUntil, blastUntil, impactMix;
    int hitFrame=-1, blastFrame=-1, breakFrame=-1;
    AudioClip[] shots;
    AudioClip targetHitClip, breakClip, explodeClip, dryClip, gateClip, readyClip;
    AudioClip Shot => shots[game.selected];
    int lastShots, lastOverheat, lastDry;

    public void Init(GameBootstrap g)
    {
        game = g;
        hud = GetComponent<RaceHUD>();
        for (int i = 0; i < level.Length; i++)
            level[i] = Mathf.Clamp(PlayerPrefs.GetInt("volume." + i, 4), 0, 4);
        menu = gameObject.AddComponent<AudioSource>();
        menu.playOnAwake = false;
        menu.ignoreListenerPause = true;
        screenMusic = Loop(null, 0);
        select = Read("Select");
        titleHit = Read("TitleHit");
        confirm = Read("Accept");
        signals = new[] { Read("Go"), Read("One"), Read("Two"), Read("Three") };
        secondLap = Read("SecondLap");
        finalLap = Read("FinalLap");
        finish = Read("Finish");
        radio = gameObject.AddComponent<AudioSource>();
        music = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = radio.playOnAwake = false;
        afterglow = Read("Afterglow");
        raceMusic = Read(g.track.Route.music);
        radio.volume = VoiceGain;
        music.volume = MusicGain;
        engine = Loop(Read("Cruise"), 0f);
        wind = Loop(Read("Wind"), 0f);
        boost = Loop(Read("Burn"), 0f);
        skid = Loop(Read("Brake"), 0f);
        oneShot = gameObject.AddComponent<AudioSource>();
        oneShot.playOnAwake = false;
        hitClip = Read("HullHit");
        crashClip = Read("Crash");
        repairClip = Read("Repair");
        beepLow = Read("Count");
        beepHigh = Read("Launch");
        lapClip = Read("Lap");
        gateClip = Read("Gate");
        burnClip = Read("Afterburn");
        sprayClip = Read("Spray");
        thrust = gameObject.AddComponent<AudioSource>();
        thrust.playOnAwake=false;
        readyClip = Read("Ready");
        driftBoostClip = Read("Ignition");
        gunSrc = gameObject.AddComponent<AudioSource>();
        gunSrc.playOnAwake = false;
        shots = System.Array.ConvertAll(ShipSpec.All, spec => Read("Shot" + spec.Weapon.sound));
        rapid = new[] { Read("ShotRAPID"), Read("RapidB"), Read("RapidC") };
        beamStart = Read("BeamStart");
        beamLoop = Read("ShotECHO");
        targetHitClip = Read("Tag");
        explodeClip = Read("Blast");
        breakClip = Read("Break");
        warning = gameObject.AddComponent<AudioSource>();
        warning.playOnAwake = false;
        rear = gameObject.AddComponent<AudioSource>();
        rear.playOnAwake=false;
        rear.clip=Read("RearAlert");
        hullLowClip = Read("HullLow");
        gunHotClip = Read("GunHot");
        boostHotClip = Read("Vent");
        dryClip = Read("Dry");
        shipHitClip = Read("Contact");
        cpClip = Read("Checkpoint");
        contact = gameObject.AddComponent<AudioSource>();
        contact.playOnAwake = false;
        contact.volume = FxGain;
        // 命中・爆発の音量とは独立してロックの三連音を鳴らす。
        lockTone = gameObject.AddComponent<AudioSource>();
        lockTone.playOnAwake=false;
        lockTone.clip=Read("LockOn");
        lockTone.volume=LockVolume;
        SetDemos();
        game.cannon.RivalLocked += PlayLock;
        game.cannon.Confirmed += PlayImpact;
    }

    AudioClip shipHitClip, cpClip;
    int lastTaken, lastCp, lastCharges, lastRepairs, lastLosses;
    bool finishPlayed;

    void PlayLock()
    {
        if (Blocked || game.Paused || game.ChangingScene || game.phase != GameBootstrap.Phase.Race || FxGain<=0) return;
        lockUntil=Time.time+lockTone.clip.length;
        lockTone.volume=RaceLockVolume;
        if (Time.time<duckUntil) radio.volume=VoiceGain*SharedHeadroom;
        lockTone.Play();
        gunSrc.volume=Mathf.Min(gunSrc.volume,FxGain*.56f);
    }

    // 短い間だけ発射音、走行音とBGMを引き、徐々に戻す。ユーザー設定と声のレベルは保つ。
    void EmphasizeImpact(bool blast)
    {
        if (FxGain<=0) return;
        impactMix=1;
        hitDuckUntil=Mathf.Max(hitDuckUntil,Time.time+(blast ? .24f : .096f));
        gunSrc.volume=Mathf.Min(gunSrc.volume,FxGain*.24f);
    }

    // 同時撃破や至近の被弾でも、大きい音の先頭を重ねない。命中の後に爆発の山を作る。
    float ImpactRoom => Time.time<blastUntil ? .48f : 1f;

    void PlayBlast(float gain)
    {
        if (FxGain<=0 || blastFrame==Time.frameCount) return;
        blastFrame=Time.frameCount;
        contact.PlayOneShot(explodeClip,gain*ImpactRoom);
        blastUntil=Time.time+.38f;
    }

    void PlayImpact(HitCue hit)
    {
        if (Blocked || game.Paused || game.ChangingScene || FxGain<=0) return;
        if (hitFrame != Time.frameCount)
        {
            hitFrame=Time.frameCount;
            float gain=(hit.OnShip ? .97f : .86f)*(hit.destroyed ? .70f : 1f);
            contact.PlayOneShot(hit.OnShip ? shipHitClip : targetHitClip,gain*ImpactRoom);
        }
        if (hit.destroyed && hit.OnShip) PlayBlast(1f);
        else if (hit.destroyed && breakFrame != Time.frameCount)
        {
            breakFrame=Time.frameCount;
            contact.PlayOneShot(breakClip,.82f*ImpactRoom);
        }
        EmphasizeImpact(hit.destroyed && hit.OnShip);
    }

    // 接近音だけは耐久・過熱の順番待ちをしない。同じ連射はまとめて鳴らす。
    AudioSource warning, rear;
    float nextRear, rearUntil;
    float WarningGain => FxGain*.68f;
    AudioClip hullLowClip, gunHotClip, boostHotClip;
    bool gunPending, boostPending;
    float nextHullWarning, warningUntil;
    const float HullInterval=3f;

    void ClearWarnings(bool keepHullTimer=false)
    {
        if (rearUntil>0) rear.Stop();
        nextRear=rearUntil=0;
        if(warning.clip!=null)
        {
            warning.Stop();
            warning.clip=null;
        }
        warningUntil=0;
        if(!keepHullTimer) nextHullWarning=0;
        gunPending=boostPending=false;
    }

    void UpdateWarnings(HoverShip ship)
    {
        var gun=game.cannon;
        bool gunTrip=gun.OverheatCount!=lastOverheat;
        lastOverheat=gun.OverheatCount;
        if(game.phase!=GameBootstrap.Phase.Race || game.player.finished || ship.Recovering || FxGain<=0)
        {
            ClearWarnings();
            return;
        }

        if (ship.Incoming && !ship.RearGuard && Time.time>=nextRear)
        {
            rear.volume=WarningGain;
            rear.Play();
            rearUntil=Time.time+rear.clip.length;
            nextRear=Time.time+.76f;
        }
        gunPending=gun.Overheated && (gunPending || gunTrip);
        boostPending=ship.BoostOverheated && (boostPending || !wasHot);
        if(!ship.LowHull)
        {
            nextHullWarning=0;
            if(warning.clip==hullLowClip)
            {
                warning.Stop();
                warning.clip=null;
                warningUntil=0;
            }
        }
        float now=Time.time;
        if(now<warningUntil) return;
        // 同時なら初回の耐久警告を最優先。繰り返しだけは過熱の通知を待つ。
        bool low=ship.LowHull && now>=nextHullWarning;
        if(low && (nextHullWarning==0 || !(gunPending || boostPending)))
        {
            warning.clip=hullLowClip;
            nextHullWarning=now+HullInterval;
        }
        else if(gunPending)
        {
            warning.clip=gunHotClip;
            gunPending=false;
        }
        else if(boostPending)
        {
            warning.clip=boostHotClip;
            boostPending=false;
        }
        else return;
        warningUntil=now+warning.clip.length+.045f;
        warning.volume=WarningGain;
        warning.Play();
    }

    void UpdateWeapons()
    {
        var gun = game.cannon;
        if (gun != null)
        {
            if (gun.weapon==WeaponSpec.Beam)
            {
                // 射撃音をフレームごとに重ねず、押している間だけ同じ音源を再生する。
                lastShots=gun.ShotsFired;
                bool play=gun.BeamActive && FxGain>0;
                if (play && !gunSrc.isPlaying)
                {
                    oneShot.PlayOneShot(beamStart,.49f);
                    gunSrc.clip=beamLoop;
                    gunSrc.loop=true;
                    gunSrc.Play();
                }
                else if (!play && gunSrc.isPlaying) gunSrc.Stop();
            }
            else if (gun.ShotsFired != lastShots)
            {
                lastShots = gun.ShotsFired;
                gunSrc.pitch = 1 + .025f*Mathf.Sin(lastShots * 2.4f);
                var clip=gun.weapon==WeaponSpec.Rapid ? rapid[(lastShots+rapid.Length-1)%rapid.Length] : Shot;
                if (FxGain > 0) gunSrc.PlayOneShot(clip, .59f);
            }
            if (gun.DryFires != lastDry) { lastDry = gun.DryFires; oneShot.PlayOneShot(dryClip, 0.3f); }
        }
        var me = game.player;
        if (me != null)
        {
            // 撃たれた
            if (me.ship.HitsTaken != lastTaken)
            {
                lastTaken=me.ship.HitsTaken;
                EmphasizeImpact(false);
                contact.PlayOneShot(hitClip,.63f*ImpactRoom);
            }
            // チェックポイント通過。周回の音は別に鳴らす。
            if (me.cp != lastCp)
            {
                lastCp = me.cp;
                if (me.cp % GameBootstrap.CpPerLap != 0 && !me.finished) oneShot.PlayOneShot(cpClip, 0.5f);
            }
        }
    }

    // 加速を連打した時も噴射の頭を重ねない。加速中のゲート通過はゲート音を優先。
    void Ignite(bool gate, float pitch)
    {
        if(FxGain<=0) return;
        thrust.clip=gate ? gateClip : burnClip;
        thrust.pitch=pitch;
        thrust.Play();
    }

    AudioSource Loop(AudioClip clip, float vol)
    {
        var a = gameObject.AddComponent<AudioSource>();
        a.clip = clip;
        a.loop = true;
        a.volume = vol;
        a.playOnAwake = false;
        return a;
    }

    void Announce()
    {
        int signal = game.Signal;
        if (signal >= 0 && signal != lastCount)
        {
            Call(signals[signal]);
            oneShot.PlayOneShot(signal == 0 ? beepHigh : beepLow, .24f);
        }
        lastCount = signal;
        if (game.phase == GameBootstrap.Phase.Race && !racing)
        {
            racing = true;
            PlayMusic(raceMusic,true);
        }
        if (game.player.finished)
        {
            if (finishPlayed)
            {
                // 早めに結果を開いてもゴール曲を最後まで聴かせる。
                if (music.clip==afterglow && Time.time-musicEpoch>=afterglow.length)
                    PlayMusic(Read("Podium"),true);
                return;
            }
            finishPlayed = true;
            lockTone.Stop();
            if (gunSrc.loop) gunSrc.Stop();
            thrust.Stop();
            lockUntil=0;
            Call(finish);
            PlayMusic(afterglow,false,MusicGain*.48f);
        }
        else if (game.lap > 1 && game.lap != lastLap)
        {
            Call(game.lap == GameBootstrap.Laps ? finalLap : secondLap);
            oneShot.PlayOneShot(lapClip, .24f);
        }
        lastLap = game.lap;
    }

    void Update()
    {
        if (game == null || game.ship == null || game.ChangingScene || Blocked) return;
        if (sampleUntil > 0 && Time.unscaledTime >= sampleUntil) StopSample();
        if (game.phase==GameBootstrap.Phase.Select || (game.Paused && hud.ShowingOptions))
        {
            UpdateScreenMusic();
            return;
        }
        // カウントダウンと、オプションを閉じた後のポーズ画面には曲を持ち越さない。
        StopScreenMusic();
        if (game.Paused) return;
        ResumeLoops();
        var ship = game.ship;
        float dt = Time.deltaTime;
        float sn = Mathf.Clamp01(ship.Speed / ship.maxSpeed);
        float boostN = Mathf.Clamp01((ship.Speed - ship.maxSpeed) / (ship.boostMaxSpeed - ship.maxSpeed));

        Announce();
        UpdateWarnings(ship);
        bool speaking = Time.time < duckUntil;
        if (Time.time>=hitDuckUntil) impactMix=Mathf.MoveTowards(impactMix,0,dt*6.5f);
        // 三連音が響く間だけ背景と発射音に余裕を作り、最後の音の後で戻す。
        float cue=Mathf.Clamp01((lockUntil-Time.time)*24);
        float alert=Mathf.Clamp01((Mathf.Max(warningUntil,rearUntil)-Time.time)*15);
        // 警告はアナウンス・ロック音から独立させ、その間だけエンジンや曲の音量を下げる。
        warning.volume=WarningGain*(speaking?.77f:1)*(1-.20f*cue)*(1-.14f*impactMix)*(Time.time<rearUntil?.45f:1);
        lockTone.volume=RaceLockVolume;
        // 同時に鳴る銃声と点火音にだけ余裕を作る。単独時の音量は維持する。
        bool gate=ship.GatePasses!=lastGate;
        bool ignite=gate || (ship.Boosting && !wasBoosting);
        // HUDと同じ連続通過数を使う。2個目から半音ずつ上げ、次の単発や手動点火は原音に戻す。
        float pitch=gate && ship.GateStreak>1 ? Mathf.Pow(2f,(ship.GateStreak-1)/12f) : 1f;
        if(ignite) ignitionUntil=Time.time+(gate ? gateClip : burnClip).length/pitch;
        if(game.cannon.weapon==WeaponSpec.Beam)
        {
            if(game.cannon.BeamActive) shotUntil=Time.time+.065f;
        }
        else if(game.cannon.ShotsFired!=lastShots) shotUntil=Time.time+Shot.length;
        float overlap=Mathf.Clamp01((Mathf.Min(shotUntil,ignitionUntil)-Time.time)*16);
        float roomForPair=Mathf.Lerp(1,SharedHeadroom,overlap);
        float strength=(ignite ? gate : thrust.clip==gateClip) ? .94f : .84f;
        thrust.volume=FxGain*strength*roomForPair*(1-.32f*alert)*(1-impactMix*.54f)*(1-cue*.44f)*(speaking?.51f:1);
        float bed = (1-alert*.4f) * (1-cue*.33f) * (1-impactMix*.57f) * AmbienceGain * .78f * (finishPlayed ? .17f : speaking ? .43f : 1);
        radio.volume = VoiceGain*Mathf.Lerp(1,SharedHeadroom,cue);
        float mix = finishPlayed ? (music.clip==afterglow ? 1f : .60f)
            : .54f*(1-.38f*alert)*(1-.48f*impactMix)*(1-.30f*cue);
        music.volume = Mathf.MoveTowards(music.volume, MusicGain * mix * (speaking ? .48f : 1), dt*1.3f);
        oneShot.volume = FxGain * (finishPlayed ? .08f : speaking ? .56f : 1);
        gunSrc.volume = oneShot.volume * roomForPair * (1-alert*.40f) * (1-impactMix*.76f) * (1-cue*.44f);
        if (game.cannon.weapon==WeaponSpec.Beam) gunSrc.volume*=.59f;
        contact.volume = FxGain * (finishPlayed ? .08f : speaking ? .68f : 1);

        if (ship.Recovering) bed *= .11f;
        // アクセルを入れた瞬間に持続噴射へ。離すと巡航音に滑らかに戻す。
        float blend=1-Mathf.Exp(-dt*7);
        thrustMix=Mathf.Lerp(thrustMix,ship.Boosting ? 1:0,1-Mathf.Exp(-dt*(ship.Boosting?15:6)));
        engine.pitch=Mathf.Lerp(engine.pitch,.69f+.43f*sn,blend);
        engine.volume=bed*(.115f+.197f*sn)*(1-.73f*thrustMix);
        wind.volume=bed*sn*sn*(.236f-.108f*thrustMix);
        wind.pitch=Mathf.Lerp(wind.pitch,.72f+.41f*sn,blend);
        boost.volume=bed*.54f*thrustMix;
        boost.pitch=Mathf.Lerp(boost.pitch,.82f+.23f*boostN,blend);
        float skidTarget = ship.Drifting ? 0.28f : (ship.Braking && ship.Speed > 20f ? 0.12f : 0f);
        skid.volume = Mathf.Lerp(skid.volume, skidTarget * bed, 1f - Mathf.Exp(-12f * dt));
        skid.pitch = 0.8f + sn * 0.4f;

        if (finishPlayed) return;
        if (ship.Losses != lastLosses)
        {
            lastLosses = ship.Losses;
            lastTaken = ship.HitsTaken;
            gunSrc.Stop();
            thrust.Stop();
            EmphasizeImpact(true);
            PlayBlast(1f);
        }
        if (ship.Recovering) { wasBoosting=false; wasHot=ship.BoostOverheated; return; }
        if (ship.Repairs != lastRepairs)
        {
            lastRepairs=ship.Repairs;
            oneShot.PlayOneShot(repairClip,.40f);
        }
        if (ship.Charges != lastCharges)
        {
            lastCharges=ship.Charges;
            if (!wasHot || ship.BoostOverheated) oneShot.PlayOneShot(readyClip,.56f);
        }
        if (ignite)
        {
            lastGate = ship.GatePasses;
            Ignite(gate,pitch);
        }
        float spray=game.track.DistancePastFalls(ship.Progress);
        if(spray>=0 && spray<48 && lastWaterLap!=game.lap)
        {
            lastWaterLap=game.lap;
            oneShot.PlayOneShot(sprayClip,.8f);
        }
        if (ship.BoostOverheated != wasHot)
        {
            wasHot = ship.BoostOverheated;
            if (!wasHot && !ship.Boosting) oneShot.PlayOneShot(readyClip, .42f);
        }
        wasBoosting = ship.Boosting;

        if (ship.WallHits != lastHits)
        {
            lastHits = ship.WallHits;
            float room=impactMix>0 ? .46f : 1;
            oneShot.PlayOneShot(crashClip,room*(.5f + ship.Impact * .5f));
        }
        if (ship.DriftBoosts != lastDriftBoosts)
        {
            lastDriftBoosts = ship.DriftBoosts;
            oneShot.PlayOneShot(driftBoostClip, 0.6f);
        }

        UpdateWeapons();
    }
}
