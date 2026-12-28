"""영웅 특수 공격 소리 4개와 훈련소 병사의 칼 소리 2개를 이미 구운 효과음(Assets/Audio/Sfx, 모두 CC0)에서 만든다. 표준 라이브러리만 쓴다.

사용법: python3 -I tools/audio/hero_sfx.py <Sfx 폴더> <나갈 폴더>
예)     python3 -I tools/audio/hero_sfx.py Assets/Audio/Sfx Assets/Audio/Sfx

하는 일: 높낮이 바꾸기(다시 뽑기), 겹치기, 끝 부드럽게 줄이기, 가장 큰 값 맞추기.
가장 큰 0.1초의 크기(dB, 가중치 없음)를 적어 주므로 FxBuilder.Volume의 배율을 맞출 때 쓴다.
무엇을 어디서 가져왔는지는 docs/ASSETS.md "소리" 표에 적는다.
"""
import array
import math
import pathlib
import sys
import wave

RATE = 44100
PEAK = 0.84


def load(folder, name):
    with wave.open(str(folder / f"{name}.wav"), "rb") as w:
        assert w.getnchannels() == 1 and w.getsampwidth() == 2 and w.getframerate() == RATE, name
        data = array.array("h", w.readframes(w.getnframes()))
    return [x / 32768 for x in data]


def pitched(sound, factor):
    """factor배 높게(짧게) 다시 뽑는다."""
    length = int(len(sound) / factor)
    out = []
    for i in range(length):
        at = i * factor
        j = int(at)
        k = min(j + 1, len(sound) - 1)
        out.append(sound[j] + (sound[k] - sound[j]) * (at - j))
    return out


def mix(*layers):
    """(소리, 시작 초, 크기) 여러 개를 겹친다."""
    end = max(int(start * RATE) + len(sound) for sound, start, _ in layers)
    out = [0.0] * end
    for sound, start, gain in layers:
        first = int(start * RATE)
        for i, x in enumerate(sound):
            out[first + i] += x * gain
    return out


def faded(sound, fade_in=0.0, fade_out=0.05):
    n_in, n_out = int(fade_in * RATE), int(fade_out * RATE)
    out = list(sound)
    for i in range(min(n_in, len(out))):
        out[i] *= i / n_in
    for i in range(min(n_out, len(out))):
        out[-1 - i] *= i / n_out
    return out


def loudness(sound):
    window = RATE // 10
    squares = [x * x for x in sound] + [0.0] * window
    total, best = sum(squares[:window]), 0.0
    for i in range(window, len(squares)):
        best = max(best, total)
        total += squares[i] - squares[i - window]
    return 10 * math.log10(max(1e-12, best / window))


def save(path, sound):
    peak = max(abs(x) for x in sound)
    scaled = [x * PEAK / peak for x in sound]
    data = array.array("h", (int(round(max(-1.0, min(1.0, x)) * 32767)) for x in scaled))
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data.tobytes())
    print(f"{path.name}: {len(scaled) / RATE:.2f}초, 크기 {loudness(scaled):.1f} dB")


def short(sound, seconds):
    return sound[:int(seconds * RATE)]


def soldier_sfx(s, target):
    """훈련소 병사의 칼 부딪는 소리 둘. 유리 소리를 낮춰 쇳소리처럼 + 짧은 타격음."""
    save(target / "SwordClash_1.wav", faded(mix((short(pitched(s("MagicHit_2"), 1.25), 0.22), 0.0, 1.0), (short(pitched(s("Freeze_2"), 1.6), 0.18), 0.0, 0.45),
                                                 (short(s("ArrowHit_1"), 0.15), 0.0, 0.5)), fade_out=0.08))
    save(target / "SwordClash_2.wav", faded(mix((short(pitched(s("MagicHit_3"), 1.1), 0.22), 0.0, 1.0), (short(pitched(s("Freeze_1"), 1.45), 0.18), 0.01, 0.4),
                                                 (short(s("ArrowHit_2"), 0.15), 0.0, 0.5)), fade_out=0.08))


def main(source, target):
    s = lambda name: load(source, name)
    # 도발의 함성: 해골 왕의 낮춘 울음을 다시 높여 사람의 고함처럼 + 짧은 징
    save(target / "HeroTaunt_1.wav", faded(mix((pitched(s("KingRoar_1"), 1.3), 0.0, 1.0), (pitched(s("Leak_1"), 1.15), 0.0, 0.35)), fade_out=0.15))
    # 도끼 회오리: 낮춘 휘두르는 소리 네 번이 점점 작게 이어진다 + 묵직한 시작
    swishes = [pitched(s(f"ArrowFire_{i}"), 0.62) for i in range(1, 5)]
    save(target / "HeroWhirl_1.wav", faded(mix((pitched(s("CatapultFire_1"), 0.9), 0.0, 0.55),
                                                *((swish, 0.04 + i * 0.24, 1.0 - 0.15 * i) for i, swish in enumerate(swishes))), fade_out=0.1))
    # 유성 부르기: 마법 소리 뒤로 낮춘 불길이 점점 커진다
    save(target / "MeteorCall_1.wav", faded(mix((s("MagicFire_1"), 0.0, 0.8), (faded(pitched(s("FireBurn_1"), 0.72), fade_in=0.5, fade_out=0.08), 0.05, 1.0)), fade_out=0.08))
    # 유성 떨어짐: 낮춘 돌 소리 + 징과 쾅 + 불길
    save(target / "MeteorImpact_1.wav", faded(mix((pitched(s("BoulderHit_1"), 0.75), 0.0, 1.0), (s("KingSummon_1"), 0.0, 0.55),
                                                   (pitched(s("FireBurn_2"), 0.9), 0.04, 0.5)), fade_out=0.2))
    soldier_sfx(s, target)
    for name in ["KingRoar_1", "BoulderHit_1", "Revive_1", "FrostPulse_1", "ArrowHit_1"]:
        print(f"(참고) {name}: 크기 {loudness(s(name)):.1f} dB")


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]))
