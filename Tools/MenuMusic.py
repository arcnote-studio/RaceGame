"""SKY GUN RACE 画面別BGM。ゲームの起動・ビルドに Python は不要。

コース選択の Level2.wav は支給音源のため、この生成・編集処理の対象外。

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
    # タイトル曲「Scramble」。Unity 側の既存の素材名を維持する。
    "Ignite": (170, "F# minor", 80, 216501,
        "Melodic electronic rock, drum and bass, aggressive breakbeat with a pounding snare, "
        "huge distorted electric guitars playing a catchy uplifting lead hook, heavy driving "
        "synth bass, cyberpunk metal. Instrumental, high energy, futuristic, 170 bpm."),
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


def crossfade(tail, lead):
    w = np.sin(np.linspace(0, np.pi/2, len(tail)))[:, None] ** 2
    tail += w * (lead - tail)


def loop(x, bpm, start, measures, overlap):
    """頭のキックを残し、直前の残響だけを終端に重ねる。単位は秒、4/4小節、ms。"""
    i = round(start * RATE)
    n = round(measures * 240 * RATE / bpm)
    k = round(overlap * RATE / 1000)
    if i < k or i+n > len(x):
        raise ValueError("音源の長さを確認してください")
    y = x[i:i+n].copy()
    crossfade(y[-k:], x[i-k:i])
    return y


def master(title, path):
    x, sr = sf.read(path)
    if sr != 48000 or x.ndim != 2 or x.shape[1] != 2:
        raise ValueError(f"{path} は 48 kHz ステレオの原音が必要です")
    x = signal.resample_poly(x, 1, 2, axis=0)
    hp = signal.butter(2, 28, "highpass", fs=RATE, output="sos")
    x = signal.sosfiltfilt(hp, x, axis=0)
    if title == "Ignite":
        # 165 BPM。ロゴの合体（0.46秒）でギターに入るよう、ドラムの最後から開始。
        # 中間部の繰り返し8小節を省いて、後半のフィルから冒頭に戻す。
        bar = 240 / 165
        cut = round(21 * bar * RATE)
        skip = round(8 * bar * RATE)
        k = round(.075 * RATE)
        crossfade(x[cut-k:cut], x[cut+skip-k:cut+skip])
        x = np.concatenate((x[:cut], x[cut+skip:]))
        y = loop(x, 165, 1.010, 28, 74)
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
