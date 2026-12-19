"""받아 둔 CC0 소리에서 Assets/Audio의 파일을 만든다. (macOS, numpy 필요)

사용법: python3 -I tools/audio/bake.py <받은 묶음 폴더> <나갈 폴더>

하는 일: 앞의 빈 소리 자르기, 필요하면 겹치기, 낮은 울림 걷기, 끝 부드럽게 줄이기,
같은 효과음끼리 들리는 크기 맞추기, 음악의 반복 이음매 만들기.
무엇을 어디서 가져왔는지는 docs/ASSETS.md에도 적는다.
"""
import pathlib
import subprocess
import sys
import tempfile

import numpy as np

RATE = 44100
PEAK = 0.84  # 가장 큰 값. 압축으로 조금 넘쳐도 깨지지 않게 남겨 둔다


def decode(path, channels=1):
    with tempfile.NamedTemporaryFile(suffix=".wav") as out:
        subprocess.run(["afconvert", "-f", "WAVE", "-d", f"LEI16@{RATE}", "-c", str(channels), "--src-complexity", "bats", str(path), out.name], check=True)
        data = pathlib.Path(out.name).read_bytes()
    at = 12
    while data[at:at + 4] != b"data":
        at += 8 + int.from_bytes(data[at + 4:at + 8], "little")
    size = int.from_bytes(data[at + 4:at + 8], "little")
    return np.frombuffer(data[at + 8:at + 8 + size], "<i2").reshape(-1, channels).astype(float) / 32768


def save(path, sound, rate=RATE, flac=False):
    sound = np.atleast_2d(sound.T).T
    body = (np.clip(sound, -1, 1) * 32767).round().astype("<i2").tobytes()
    channels = sound.shape[1]
    head = b"RIFF" + (36 + len(body)).to_bytes(4, "little") + b"WAVEfmt " + (16).to_bytes(4, "little") + (1).to_bytes(2, "little") \
        + channels.to_bytes(2, "little") + rate.to_bytes(4, "little") + (rate * channels * 2).to_bytes(4, "little") \
        + (channels * 2).to_bytes(2, "little") + (16).to_bytes(2, "little") + b"data" + len(body).to_bytes(4, "little")
    path.write_bytes(head + body)
    if flac:
        subprocess.run(["afconvert", "-f", "flac", "-d", "flac@32000", "--src-complexity", "bats", "-r", "127", str(path), str(path.with_suffix(".flac"))], check=True)
        path.unlink()


def filtered(sound, gain):
    spectrum = np.fft.rfft(sound, axis=0)
    hz = np.fft.rfftfreq(len(sound), 1 / RATE)
    shape = gain(hz)
    return np.fft.irfft(spectrum * (shape if sound.ndim == 1 else shape[:, None]), len(sound), axis=0)


def highpass(sound, cut):
    padded = np.concatenate([np.zeros(2048), sound, np.zeros(4096)])
    return filtered(padded, lambda hz: 1 / np.sqrt(1 + (cut / np.maximum(hz, 1)) ** 4))[2048:2048 + len(sound)]


def lowpass(sound, cut):
    return filtered(sound, lambda hz: 1 / np.sqrt(1 + (hz / cut) ** 4))


def a_weight(hz):
    f2 = np.maximum(hz, 1.0) ** 2
    ra = 12194 ** 2 * f2 ** 2 / ((f2 + 20.6 ** 2) * np.sqrt((f2 + 107.7 ** 2) * (f2 + 737.9 ** 2)) * (f2 + 12194 ** 2))
    return ra * 1.2589


def loudness(sound):
    """사람 귀의 감도를 흉내 낸, 가장 큰 0.1초의 크기(dB)."""
    heard = filtered(np.concatenate([sound, np.zeros(4410)]), a_weight) ** 2
    total = np.concatenate([[0], np.cumsum(heard)])
    return 10 * np.log10(max(1e-12, ((total[4410:] - total[:-4410]) / 4410).max()))


def trimmed(sound, seconds=None, fade=0.03):
    loud = np.abs(sound) > np.abs(sound).max() * 0.04
    start = max(0, int(np.argmax(loud)) - 60)
    sound = sound[start:]
    end = len(sound) if seconds is None else min(len(sound), int(seconds * RATE))
    sound = sound[:end].copy()
    sound[:40] *= np.linspace(0, 1, 40)
    n = min(len(sound), int(fade * RATE))
    sound[-n:] *= np.linspace(1, 0, n) ** 2
    return sound


def mixed(*layers):
    """(소리, 시작 초, 크기)를 겹친다. 크기는 겹치기 전에 최댓값을 1로 맞춘 뒤의 배율이다."""
    total = np.zeros(max(int(at * RATE) + len(s) for s, at, _ in layers))
    for sound, at, gain in layers:
        i = int(at * RATE)
        total[i:i + len(sound)] += sound / np.abs(sound).max() * gain
    return total


def pressed(sound, drive):
    """뾰족한 꼭대기만 눌러, 같은 최댓값에서 더 단단하게 들리게 한다."""
    return np.tanh(sound / np.abs(sound).max() * drive)


def level(variants):
    """같은 효과음끼리 들리는 크기를 맞추고, 모두 PEAK를 넘지 않는 가장 큰 크기로 올린다."""
    loud = [loudness(s) for s in variants]
    room = min(20 * np.log10(PEAK / np.abs(s).max()) + l for s, l in zip(variants, loud))
    return [s * 10 ** ((room - l) / 20) for s, l in zip(variants, loud)], room


def main(source, target):
    source, target = pathlib.Path(source), pathlib.Path(target)
    kenney, rpg, sfx, ui = source / "audio-rpg-kenney/x/OGG", source / "audio-80rpg/x", source / "audio-100sfx/x", source / "audio-interface/x/Audio"
    swish, bones = source / "audio-swishes/x/swishes", source / "audio-bones/x"

    def get(folder, name, seconds=None, cut=70, fade=0.03):
        path = next(p for p in (folder / f"{name}.ogg", folder / f"{name}.wav") if p.exists())
        return trimmed(highpass(decode(path)[:, 0], cut), seconds, fade)

    clack = [get(rpg, "wood_02"), get(rpg, "wood_05"), get(rpg, "wood_03")]
    sounds = {
        # 나무 말을 판에 내려놓는 "톡"
        "Place": [mixed((get(rpg, "wood_03"), 0, 1), (get(kenney, "footstep08"), 0, .55)), mixed((get(rpg, "wood_05"), 0, 1), (get(kenney, "footstep06"), 0, .55))],
        # 부품 셋이 차례로 맞물리고, 다 맞았을 때 맑은 종소리
        "Upgrade": [mixed((clack[0], 0, .45), (clack[1], .09, .55), (clack[2], .20, .8), (get(ui, "confirmation_002"), .235, .55), (get(rpg, "item_gem_04"), .27, .22))],
        "Sell": [mixed((get(kenney, "handleCoins"), 0, 1), (clack[1], 0, .35))],
        # 활시위 튕김 위에 짧은 바람 소리
        "ArrowFire": [mixed((get(swish, f"swish-{a}"), 0, .8), (get(ui, f"pluck_00{b}"), 0, .5)) for a, b in ((10, 1), (11, 2), (12, 1), (13, 2))],
        "ArrowHit": [get(sfx, "hit_01", .16), get(sfx, "hit_02", .16), mixed((get(rpg, "wood_02"), 0, 1), (get(bones, "0"), 0, .5))],
        # 팔이 버팀목을 때리는 묵직한 나무 소리와 돌이 떠나는 바람 소리
        "CatapultFire": [mixed((get(sfx, f"door_close_0{a}", .34, fade=.12), 0, 1), (get(swish, f"swish-{b}"), .03, .5)) for a, b in ((3, 8), (4, 9))],
        # 땅을 치는 소리와 흩어지는 돌 부스러기
        "BoulderHit": [mixed((get(sfx, a, .42, fade=.15), 0, 1), (get(rpg, b, .6, fade=.2), .04, c)) for a, b, c in (("slam_02", "stones_01", .5), ("slam_03", "stones_04", .5), ("slam_04", "stones_03", .3))],
        # 불이 확 붙는 소리
        "FireBurn": [get(rpg, "spell_fire_06", .75, 120, .3), get(rpg, "spell_fire_01", .75, 120, .3)],
        # 뼈가 와르르 무너진다
        "EnemyDie": [mixed(*[(get(bones, str(n)), at, g) for n, at, g in hits]) for hits in (
            ((0, 0, 1), (2, .10, .7), (5, .21, .6), (8, .30, .35)), ((9, 0, 1), (4, .08, .7), (1, .17, .6), (3, .30, .35)),
            ((5, 0, 1), (0, .07, .6), (8, .18, .6), (6, .29, .35)), ((2, 0, 1), (9, .12, .7), (4, .20, .5), (7, .29, .35)))],
        # 성의 종이 두 번 울린다
        "Leak": [mixed((get(sfx, "gong_02", .6, 150, .25), 0, 1), (get(sfx, "gong_02", .7, 150, .35), .20, .8), (get(sfx, "slam_02", .3, fade=.15), 0, .5))],
        "WaveStart": [get(source / "audio-tuba", "fanfarehappy_0", 1.75, 90, .35)],
        "WaveClear": [mixed((get(ui, "confirmation_004", .5, fade=.15), 0, 1), (get(rpg, "item_coins_02", .5, fade=.2), .14, .5))],
        "Button": [get(sfx, "switch_01", .08)],
        "Denied": [get(ui, "error_004", .12)],
    }
    folder = target / "Sfx"
    folder.mkdir(parents=True, exist_ok=True)
    for name, variants in sounds.items():
        if name in ("Place", "CatapultFire", "BoulderHit", "EnemyDie", "ArrowHit", "Sell"):
            variants = [pressed(sound, 2.2) for sound in variants]
        variants, loud = level(variants)
        print(f"{name:13s} 크기 {loud:6.1f} dB, {len(variants)}개")
        for i, sound in enumerate(variants):
            save(folder / (f"{name}_{i + 1}.wav"), sound)

    # 장작 타는 소리. 끝을 앞머리와 겹쳐 이어 붙인다.
    fire = highpass(decode(source / "audio-fireplace/fire.wav")[:, 0], 320)
    length, blend = int(5 * RATE), int(.5 * RATE)
    start = int(6 * RATE)
    loop = fire[start:start + length].copy()
    ramp = np.linspace(0, 1, blend)
    loop[-blend:] = loop[-blend:] * np.sqrt(1 - ramp) + fire[start - blend:start] * np.sqrt(ramp)
    loop *= PEAK / np.abs(loop).max()
    limit = np.percentile(np.abs(loop), 99.8)
    loop = np.tanh(loop / limit) * limit  # 튀는 불똥만 눌러 준다
    (loop,), loud = level([loop])
    save(folder / "FireLoop.wav", loop)
    print(f"FireLoop      크기 {loud:6.1f} dB")

    folder = target / "Music"
    folder.mkdir(parents=True, exist_ok=True)

    def looped(path, beats, beat):
        """마디가 맞는 곳에서 되돌린다. 그 뒤에 남은 울림은 처음에 겹친다."""
        music, n = decode(path, 2), int(round(beats * beat * RATE))
        body, tail = music[:n].copy(), music[n:]
        body[:len(tail)] += tail[:n]
        return body

    def finish(name, music, target_db):
        mono = music.mean(1)
        rms = 20 * np.log10(np.sqrt((filtered(mono, a_weight) ** 2).mean()))
        music = music * min(10 ** ((target_db - rms) / 20), PEAK / np.abs(music).max())
        save(folder / f"{name}.wav", music, flac=True)
        print(f"{name:13s} {len(music) / RATE:.2f}초, 크기 {20 * np.log10(np.sqrt((filtered(music.mean(1), a_weight) ** 2).mean())):.1f} dB")

    finish("Menu", looped(source / "audio-minstrel/Loop_Minstrel_Dance_0.wav", 120, 60 / 130), -24)
    finish("Battle", looped(source / "audio-battle/battle_1.wav", 120, 60 / 105), -24)

    def opening(path, seconds, fade):
        music = decode(path, 2)[:int(seconds * RATE)].copy()
        n = int(fade * RATE)
        music[-n:] *= (np.linspace(1, 0, n) ** 2)[:, None]
        music[:40] *= np.linspace(0, 1, 40)[:, None]
        return music

    finish("Win", opening(source / "audio-victory/victory.wav", 6.7, .6), -17)
    finish("Lose", opening(source / "audio-defeat/defeat.wav", 7.1, 2.2), -17)


main(*sys.argv[1:])
