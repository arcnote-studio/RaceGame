"""SKY GUN RACE 画面別BGM。ゲームの起動・ビルドに Python は不要。

python Tools/MenuMusic.py <48 kHz原音のディレクトリ>
初めて生成する場合は ACE-Step 1.5 の環境で --ace-root <導入先> も指定。
生成時の環境差で拍がずれた場合は、各曲の切り出し位置を再確認する。
"""
import argparse
from pathlib import Path

import numpy as np
from scipy import signal
import soundfile as sf

OUTPUT = Path(__file__).resolve().parents[1] / "Assets/Resources/RaceAudio"
RATE = 24000
# ローカルの text2music。参照音声、追加学習、歌声、外部サンプルは使わない。
# 依頼したテンポと実音のテンポは異なるため、編集には下の実測値を使用。
SONGS = {
    "Ignite": (164, "D minor", 68, 118706,
        "Fast melodic hard rock with a futuristic electronic edge, instrumental game opening "
        "theme, 164 BPM. A thrilling doubled electric guitar hook with punchy accents, chugging "
        "heavy rhythm guitars and a driving big beat electronic breakbeat from the first second. "
        "A catchy singable high distorted guitar melody, live bass, fierce snare, sparkling "
        "synth arpeggios and metallic percussion, short stop time fills, surges into an "
        "exhilarating soaring refrain. Clean energetic instrumental mix."),
    "GridRush": (160, "B minor", 78, 963211,
        "Euphoric instrumental futuristic racing game soundtrack, melodic synth rock, high "
        "energy drum and bass breakbeats, hard driving groovy distorted bassline and bright "
        "syncopated chiptune arpeggios, catchy electric guitar melody, punchy snare and double "
        "time metallic hi-hats, joyful and exhilarating, 160 BPM."),
    "Transit": (120, "D minor", 77, 328919,
        "Instrumental futuristic racing menu soundtrack, sophisticated melodic deep electronic "
        "house, smooth spacey chill groove at 120 BPM, crisp metallic drum machine with "
        "syncopated hi hats, warm round synth bass, soft electric piano seventh chords and "
        "delayed clean guitar harmonics alternating with delicate cascading plucked synth "
        "sequences. Memorable short phrases with breathing space, smooth airy stereo, hypnotic "
        "steady pulse."),
    "Podium": (130, "D major", 87, 538842,
        "pop punk, energetic melodic rock, bright electric guitar lead, driving pop rock drums, "
        "distorted power chords, catchy uplifting hook, instrumental"),
}


def generate(missing, root):
    import os
    import sys

    os.chdir(root)
    sys.path.insert(0, str(root))
    os.environ.update(HF_HUB_OFFLINE="1", TRANSFORMERS_OFFLINE="1",
                      HF_HUB_DISABLE_TELEMETRY="1", GRADIO_ANALYTICS_ENABLED="False")
    from acestep.handler import AceStepHandler
    from acestep.inference import GenerationParams, GenerationConfig, generate_music

    engine = AceStepHandler()
    status, ok = engine.initialize_service(
        project_root=str(root), config_path="acestep-v15-turbo", device="cuda",
        offload_to_cpu=True, offload_dit_to_cpu=False, use_flash_attention=False,
        compile_model=False)
    if not ok:
        raise RuntimeError(status)
    for title, dest in missing.items():
        bpm, key, seconds, seed, prompt = SONGS[title]
        params = GenerationParams(
            task_type="text2music", caption=prompt, lyrics="[Instrumental]",
            instrumental=True, bpm=bpm, timesignature="4", keyscale=key,
            duration=seconds, vocal_language="unknown", inference_steps=8,
            guidance_scale=1.0, seed=seed, thinking=False, use_cot_metas=False,
            use_cot_caption=False, use_cot_language=False)
        config = GenerationConfig(batch_size=1, seeds=[seed], use_random_seed=False,
                                  audio_format="wav")
        dest.parent.mkdir(parents=True, exist_ok=True)
        result = generate_music(engine, None, params=params, config=config,
                                save_dir=str(dest.parent))
        if not result.success:
            raise RuntimeError(result.status_message)
        Path(result.audios[0]["path"]).rename(dest)


def loop(x, bpm, start, measures, overlap):
    """頭のキックを残し、直前の残響だけを終端に重ねる。単位は秒、4/4小節、ms。"""
    i = round(start * RATE)
    n = round(measures * 240 * RATE / bpm)
    k = round(overlap * RATE / 1000)
    if i < k or i+n > len(x):
        raise ValueError("音源の長さを確認してください")
    y = x[i:i+n].copy()
    w = np.sin(np.linspace(0, np.pi/2, k))[:, None] ** 2
    y[-k:] += w * (x[i-k:i] - y[-k:])
    return y


def master(title, path):
    x, sr = sf.read(path)
    if sr != 48000 or x.ndim != 2 or x.shape[1] != 2:
        raise ValueError(f"{path} は 48 kHz ステレオの原音が必要です")
    x = signal.resample_poly(x, 1, 2, axis=0)
    hp = signal.butter(2, 28, "highpass", fs=RATE, output="sos")
    x = signal.sosfiltfilt(hp, x, axis=0)
    if title == "Ignite":
        # ギターの中域に並列で軽く歪みを足す。サビ16小節を先頭に移し、
        # 8小節のビルドアップとブレイクから元のサビに自然につなぐ。
        band = signal.butter(2, (340, 4300), "bandpass", fs=RATE, output="sos")
        mid = signal.sosfiltfilt(band, x, axis=0)
        x += .038 * np.tanh(7 * mid)
        y = loop(x, 165, 34.818 - 8*240/165, 24, 62)
        y = np.roll(y, -round(8*240*RATE/165), axis=0)
    elif title == "GridRush":
        # 静かなイントロを外し、リフ16小節＋ドラムのリズムが変わる8小節を循環。
        y = loop(x, 160, 24.033, 24, 52)
    elif title == "Transit":
        y = loop(x, 120, 16, 24, 82)
    else:
        y = loop(x, 128, 7.5, 24, 48)
    # ステレオのバランスを保ち、効果音用の余裕を残す。
    y *= .84 / np.abs(y).max()
    sf.write(OUTPUT / (title + ".wav"), y, RATE, subtype="PCM_16")
    print(title, f"{len(y)/RATE:.3f}s RMS {20*np.log10(np.mean(y*y)**.5):.2f} dBFS")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("--ace-root", type=Path)
    args = parser.parse_args()
    paths = {k: args.source.resolve() / f"{k}{v[3]}.wav" for k, v in SONGS.items()}
    missing = {k: p for k, p in paths.items() if not p.is_file()}
    if missing:
        if not args.ace_root:
            parser.error("原音がありません。生成するには --ace-root を指定してください")
        generate(missing, args.ace_root.resolve())
    for name, path in paths.items():
        master(name, path)
