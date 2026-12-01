#!/usr/bin/env python3
"""《退租時請把房間帶走》程序音效產生器（全部合成，沒有外部素材）。

  python3 Tools/gen_audio.py

輸出 22.05 kHz 單聲道 16-bit WAV 到 Assets/_MoveOut/Art/Audio/。
環境音另外輸出 *_muffled.wav（低通＋變小），給「關著的門後」與「封存盒裡」用
（WebGL 不支援 AudioLowPassFilter，所以先烤好）。
"""
import math
import os
import wave

import numpy as np
from scipy import signal

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_MoveOut", "Art", "Audio")
os.makedirs(OUT, exist_ok=True)
SR = 22050
RNG = np.random.default_rng(7)


def t(sec):
    return np.arange(int(sec * SR)) / SR


def write(name, x, peak=0.89):
    x = np.asarray(x, dtype=np.float64)
    m = np.max(np.abs(x)) if len(x) else 1
    if m > 1e-9:
        x = x / m * peak
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print("wrote", name, f"{len(x) / SR:.2f}s")


def padd(*xs):
    n = max(len(x) for x in xs)
    out = np.zeros(n)
    for x in xs:
        out[:len(x)] += x
    return out


def noise(sec):
    return RNG.standard_normal(int(sec * SR))


def lp(x, f, order=2):
    b, a = signal.butter(order, min(f / (SR / 2), 0.99), "low")
    return signal.lfilter(b, a, x)


def hp(x, f, order=2):
    b, a = signal.butter(order, min(f / (SR / 2), 0.99), "high")
    return signal.lfilter(b, a, x)


def bp(x, f0, f1, order=2):
    b, a = signal.butter(order, [f0 / (SR / 2), min(f1 / (SR / 2), 0.99)], "band")
    return signal.lfilter(b, a, x)


def env(n, a, d, sustain=0.0, curve=4.0):
    """a 秒起音、d 秒衰減。"""
    e = np.zeros(n)
    na = max(1, int(a * SR))
    nd = max(1, int(d * SR))
    e[:na] = np.linspace(0, 1, na)
    k = min(n - na, nd)
    if k > 0:
        e[na:na + k] = sustain + (1 - sustain) * np.exp(-curve * np.linspace(0, 1, k))
    if na + k < n:
        e[na + k:] = sustain * np.exp(-curve * np.linspace(0, 1, n - na - k))
    return e


def place(total, clip, at):
    out = np.zeros(int(total * SR))
    i = int(at * SR)
    j = min(len(out), i + len(clip))
    out[i:j] += clip[:j - i]
    return out


def mix(total, parts):
    out = np.zeros(int(total * SR))
    for clip, at, g in parts:
        i = int(at * SR)
        j = min(len(out), i + len(clip))
        if j > i:
            out[i:j] += clip[:j - i] * g
    return out


def thump(f=80, dur=0.35, click=0.3, body_noise=0.5):
    n = int(dur * SR)
    tt = np.arange(n) / SR
    sweep = f * (1 + 1.5 * np.exp(-tt * 40))
    tone = np.sin(2 * np.pi * np.cumsum(sweep) / SR) * np.exp(-tt * 14)
    nz = lp(noise(dur), 600) * np.exp(-tt * 30) * body_noise
    ck = hp(noise(dur), 2000) * np.exp(-tt * 300) * click
    return tone + nz + ck


def knock(f=420, dur=0.18, q=30):
    n = int(dur * SR)
    tt = np.arange(n) / SR
    tone = np.sin(2 * np.pi * f * tt) * np.exp(-tt * q) + 0.5 * np.sin(2 * np.pi * f * 2.3 * tt) * np.exp(-tt * q * 1.6)
    ck = bp(noise(dur), 1500, 5000) * np.exp(-tt * 200) * 0.6
    return tone + ck


def ring(freqs, dur, decay=3.0, amp=None):
    tt = t(dur)
    out = np.zeros(len(tt))
    for k, f in enumerate(freqs):
        a = 1.0 if amp is None else amp[k]
        out += a * np.sin(2 * np.pi * f * tt + RNG.uniform(0, 6)) * np.exp(-tt * decay * (1 + k * 0.3))
    return out


def creak(dur=0.7, f0=180, f1=320, rough=0.6):
    tt = t(dur)
    f = f0 + (f1 - f0) * (0.5 - 0.5 * np.cos(np.pi * tt / dur)) + 20 * np.sin(tt * 37)
    ph = 2 * np.pi * np.cumsum(f) / SR
    saw = 2 * (ph / (2 * np.pi) % 1) - 1
    pulses = (np.sin(ph) > 0.6).astype(float)
    x = bp(saw * 0.4 + pulses * rough, 300, 2400)
    e = np.sin(np.pi * np.clip(tt / dur, 0, 1)) ** 0.6
    am = 0.6 + 0.4 * np.sin(tt * 2 * np.pi * 9) ** 2
    return x * e * am


def rattle(dur, rate=28, f=900, decay=1.0):
    tt = t(dur)
    out = np.zeros(len(tt))
    k = 0.0
    while k < dur:
        c = knock(f * RNG.uniform(0.7, 1.3), 0.05, 90) * RNG.uniform(0.3, 1.0)
        i = int(k * SR)
        j = min(len(out), i + len(c))
        out[i:j] += c[:j - i]
        k += 1.0 / rate * RNG.uniform(0.5, 1.5)
    return out * np.exp(-tt * decay)


def scrape(dur, f0=300, f1=3000):
    tt = t(dur)
    x = bp(noise(dur), f0, f1) * (0.6 + 0.4 * lp(np.abs(noise(dur)), 15) * 3)
    return x * np.sin(np.pi * tt / dur) ** 0.5


def reverb(x, sec=0.8, wet=0.25, damp=3000):
    ir_t = t(sec)
    ir = noise(sec) * np.exp(-ir_t * 6 / sec)
    ir = lp(ir, damp)
    ir /= np.sqrt(np.sum(ir ** 2))
    y = signal.fftconvolve(x, ir)[:len(x) + len(ir) // 2]
    xx = np.concatenate([x, np.zeros(len(y) - len(x))])
    return xx * (1 - wet) + y * wet


def loopify(x, fade=0.4):
    """把結尾交叉淡入開頭，做成無縫循環。"""
    n = int(fade * SR)
    a = x[:-n].copy()
    tail = x[-n:]
    w = np.linspace(0, 1, n)
    a[:n] = a[:n] * w + tail * (1 - w)
    return a


def muffled(x, f=520, gain=0.55):
    return lp(lp(x, f), f * 1.3) * gain


# ------------------------------------------------------------------ 腳步
def steps():
    for i in range(4):
        x = padd(thump(f=RNG.uniform(70, 95), dur=0.22, click=0.15, body_noise=0.7) * 0.6,
                 knock(RNG.uniform(260, 360), 0.12, 45) * 0.25,
                 bp(noise(0.22), 800, 4000) * np.exp(-t(0.22) * 35) * 0.25)
        write(f"step_wood_{i}", reverb(x, 0.35, 0.12), 0.6)
    for i in range(3):
        x = padd(knock(RNG.uniform(600, 800), 0.18, 25) * 0.5, thump(110, 0.2, 0.3, 0.4) * 0.5,
                 ring([RNG.uniform(1800, 2200), RNG.uniform(3100, 3500)], 0.25, 18) * 0.15)
        write(f"step_metal_{i}", x, 0.6)
    for i in range(3):
        x = padd(knock(RNG.uniform(900, 1300), 0.12, 60) * 0.4, thump(140, 0.15, 0.5, 0.3) * 0.4)
        write(f"step_tile_{i}", reverb(x, 0.5, 0.2), 0.55)


# ------------------------------------------------------------------ 拿放
def handling():
    # 檯燈：輕，玻璃燈罩叮一下
    x = mix(0.6, [(scrape(0.12, 1500, 6000) * 0.3, 0.0, 1), (ring([2350, 3720, 5100], 0.5, 9, [1, 0.5, 0.3]) * 0.35, 0.03, 1)])
    write("pick_light", x, 0.55)
    x = mix(0.6, [(knock(520, 0.1, 50), 0.0, 0.6), (ring([2350, 3720], 0.45, 10, [1, 0.4]) * 0.3, 0.01, 1)])
    write("put_light", x, 0.6)
    # 椅凳：木頭叩
    x = mix(0.5, [(knock(380, 0.2, 28), 0.0, 1), (knock(300, 0.18, 30), 0.09, 0.6), (scrape(0.15, 500, 2500) * 0.3, 0.0, 1)])
    write("pick_medium", x, 0.6)
    x = mix(0.5, [(knock(340, 0.25, 22), 0.0, 1), (knock(290, 0.2, 26), 0.07, 0.7), (thump(90, 0.3, 0.2, 0.4), 0.0, 0.5)])
    write("put_medium", x, 0.7)
    # 書箱：紙箱刮地＋重
    x = mix(0.8, [(scrape(0.45, 200, 2500) * 0.6, 0.0, 1), (thump(65, 0.4, 0.1, 0.8), 0.05, 0.6), (rattle(0.3, 40, 500, 4), 0.1, 0.25)])
    write("pick_heavy", x, 0.7)
    x = mix(0.9, [(thump(55, 0.6, 0.15, 1.0), 0.0, 1), (rattle(0.35, 45, 420, 6), 0.02, 0.35), (scrape(0.2, 300, 2000) * 0.3, 0.0, 1)])
    write("put_heavy", reverb(x, 0.4, 0.15), 0.85)
    # 紙箱（封存盒）
    x = mix(0.5, [(scrape(0.25, 400, 3500) * 0.5, 0.0, 1), (thump(120, 0.25, 0.4, 0.5), 0.0, 0.4)])
    write("pick_box", x, 0.6)
    x = mix(0.5, [(thump(100, 0.35, 0.4, 0.7), 0.0, 1), (scrape(0.12, 600, 4000) * 0.3, 0.0, 1)])
    write("put_box", x, 0.7)


# ------------------------------------------------------------------ 門牌、膠帶
def plates():
    x = mix(0.7, [(knock(2400, 0.04, 200), 0.0, 0.8), (knock(1900, 0.05, 160), 0.08, 0.7),
                  (bp(noise(0.3), 1500, 6000) * np.exp(-t(0.3) * 8) * 0.25, 0.12, 1),
                  (ring([3100, 4700], 0.4, 12, [0.5, 0.3]), 0.0, 0.3)])
    write("plate_unclip", x, 0.6)
    x = mix(0.5, [(knock(2600, 0.04, 220), 0.0, 1.0), (knock(2100, 0.03, 260), 0.035, 0.8), (ring([3300], 0.3, 14), 0.0, 0.25)])
    write("plate_clip", x, 0.6)
    tt = t(0.6)
    rip = bp(noise(0.6), 600, 7000) * (0.5 + 0.5 * (np.sin(tt * 2 * np.pi * 70) > 0.2)) * np.exp(-tt * 3)
    write("tape_peel", rip, 0.5)
    tt = t(0.9)
    rip = bp(noise(0.9), 500, 6500) * (0.4 + 0.6 * (np.sin(tt * 2 * np.pi * 55 + np.sin(tt * 9)) > 0)) * np.minimum(1, tt * 10) * np.exp(-tt * 1.4)
    write("tape_long", rip, 0.55)
    x = mix(0.4, [(thump(160, 0.2, 0.6, 0.4), 0.0, 1), (bp(noise(0.15), 1000, 5000) * np.exp(-t(0.15) * 30), 0.0, 0.5)])
    write("tape_slap", x, 0.6)


# ------------------------------------------------------------------ 門
def doors():
    x = mix(1.2, [(knock(900, 0.05, 120), 0.0, 0.8), (knock(700, 0.04, 150), 0.04, 0.6), (creak(0.9, 160, 260, 0.5) * 0.5, 0.1, 1)])
    write("door_open", reverb(x, 0.5, 0.15), 0.6)
    x = mix(0.8, [(thump(85, 0.4, 0.4, 0.6), 0.0, 1), (knock(1100, 0.06, 90), 0.02, 0.7), (knock(850, 0.05, 120), 0.07, 0.4)])
    write("door_close", reverb(x, 0.5, 0.15), 0.7)
    x = mix(1.0, [(knock(1300, 0.04, 140), 0.0, 0.5), (creak(0.7, 300, 520, 0.8) * 0.45, 0.05, 1)])
    write("wardrobe_open", x, 0.55)
    x = mix(0.5, [(knock(600, 0.12, 40), 0.0, 1), (knock(520, 0.12, 45), 0.05, 0.8), (thump(130, 0.2, 0.3, 0.3), 0.0, 0.4)])
    write("wardrobe_close", x, 0.6)
    tt = t(1.6)
    roll = rattle(1.6, 34, 1000, 0.2) * 0.7 + bp(noise(1.6), 200, 1500) * 0.3 * (0.6 + 0.4 * np.sin(tt * 2 * np.pi * 6))
    roll *= np.minimum(1, tt * 6) * np.minimum(1, (1.6 - tt) * 4)
    write("shutter_open", mix(1.8, [(roll, 0.0, 1), (knock(500, 0.15, 30), 1.5, 0.5)]), 0.6)
    write("shutter_close", mix(1.8, [(roll[::-1] * 0.9, 0.0, 1), (thump(70, 0.5, 0.6, 0.9), 1.45, 1.0)]), 0.7)
    x = mix(1.0, [(knock(1500, 0.05, 120), 0.0, 0.7), (ring([2900, 4300], 0.5, 9, [0.4, 0.2]), 0.02, 0.5), (creak(0.6, 220, 300, 0.3) * 0.3, 0.1, 1)])
    write("glass_open", x, 0.55)
    x = mix(0.8, [(thump(100, 0.3, 0.4, 0.5), 0.0, 1), (ring([2700, 4100, 5600], 0.6, 7, [0.6, 0.4, 0.2]), 0.0, 0.5)])
    write("glass_close", x, 0.6)
    write("door_locked", padd(rattle(0.5, 30, 700, 3), thump(90, 0.3, 0.3, 0.3) * 0.3), 0.55)
    tt = t(0.5)
    flap = padd(bp(noise(0.5), 300, 2500) * np.exp(-tt * 9), thump(150, 0.3, 0.2, 0.3) * 0.3)
    write("box_flap", flap, 0.5)


# ------------------------------------------------------------------ 搬運板
def dolly():
    tt = t(2.0)
    rum = lp(noise(2.0), 180) * 2.0 + lp(noise(2.0), 900) * 0.3
    clicks = np.zeros(len(tt))
    for k in np.arange(0.0, 2.0, 0.125):
        c = knock(RNG.uniform(500, 700), 0.04, 150) * 0.25
        i = int(k * SR)
        clicks[i:i + len(c)] += c[:max(0, len(clicks) - i)]
    write("dolly_loop", loopify(rum * (0.85 + 0.15 * np.sin(tt * 2 * np.pi * 4)) + clicks, 0.25), 0.5)
    x = mix(0.9, [(thump(60, 0.6, 0.5, 1.0), 0.0, 1), (knock(320, 0.3, 18), 0.0, 0.6), (rattle(0.3, 50, 400, 8), 0.02, 0.3)])
    write("dolly_bump", reverb(x, 0.4, 0.15), 0.85)
    write("dolly_turn", creak(1.0, 120, 200, 0.7) * 0.6 + lp(noise(1.0), 200) * 0.6 * np.sin(np.pi * t(1.0)), 0.5)


# ------------------------------------------------------------------ 對講機、介面
def radio():
    tt = t(0.35)
    beep = np.sin(2 * np.pi * 1320 * tt) * (tt < 0.09) * 0.6
    stat = bp(noise(0.35), 800, 5000) * np.exp(-tt * 7) * 0.5
    write("radio_on", beep + stat, 0.45)
    tt = t(0.3)
    write("radio_off", bp(noise(0.3), 1000, 5000) * np.exp(-tt * 14) * 0.6 + np.sin(2 * np.pi * 880 * tt) * (tt < 0.05) * 0.3, 0.35)
    # 說話時的嘰嘰聲（很輕的音節雜訊，做成循環）
    tt = t(3.0)
    syl = np.zeros(len(tt))
    k = 0.0
    while k < 3.0:
        d = RNG.uniform(0.06, 0.13)
        f = RNG.uniform(200, 320)
        seg = t(d)
        voice = signal.sawtooth(2 * np.pi * f * seg) * np.sin(np.pi * seg / d)
        voice = bp(voice, 400, 2600)
        i = int(k * SR)
        syl[i:i + len(voice)] += voice[:max(0, len(syl) - i)]
        k += d + RNG.uniform(0.01, 0.05)
    syl = syl * 0.6 + bp(noise(3.0), 1500, 5000) * 0.08
    write("radio_chatter", loopify(syl, 0.1), 0.25)
    write("ui_tick", mix(0.25, [(knock(1800, 0.04, 140), 0.0, 1), (bp(noise(0.12), 2000, 7000) * np.exp(-t(0.12) * 40), 0.0, 0.3)]), 0.45)
    tt = t(0.45)
    f = 900 - 500 * tt / 0.45
    write("ui_undo", np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-tt * 3) * 0.4 + bp(noise(0.45), 1500, 6000) * 0.1 * np.exp(-tt * 6), 0.4)
    write("ui_page", bp(noise(0.4), 800, 7000) * np.exp(-t(0.4) * 8) * (0.5 + 0.5 * np.sin(t(0.4) * 80)), 0.4)
    write("ui_click", knock(1400, 0.06, 120), 0.4)
    write("ui_error", mix(0.3, [(np.sin(2 * np.pi * 220 * t(0.12)) * np.exp(-t(0.12) * 10), 0.0, 1), (np.sin(2 * np.pi * 180 * t(0.15)) * np.exp(-t(0.15) * 10), 0.11, 1)]), 0.35)
    write("ui_done", mix(1.0, [(ring([660, 990], 0.6, 5), 0.0, 0.5), (ring([880, 1320], 0.7, 4), 0.12, 0.5)]), 0.45)


# ------------------------------------------------------------------ 房間環境音
def ambiences():
    D = 12.0
    tt = t(D)
    # 客廳：掛鐘滴答＋冰箱低鳴
    tick = np.zeros(len(tt))
    for k in np.arange(0.0, D, 1.0):
        c = knock(2200 if int(k) % 2 else 1900, 0.03, 300) * 0.35
        i = int(k * SR)
        tick[i:i + len(c)] += c
    hum = (np.sin(2 * np.pi * 60 * tt) * 0.15 + np.sin(2 * np.pi * 120 * tt) * 0.08) * (0.8 + 0.2 * np.sin(tt * 0.5))
    room = lp(noise(D), 300) * 0.25
    living = loopify(tick + hum + room, 0.5)
    write("amb_living", living, 0.35)
    write("amb_living_muffled", muffled(living), 0.18)
    # 空房：空蕩的房間音＋一點風
    air = lp(noise(D), 400) * 0.6 + bp(noise(D), 300, 1200) * 0.15 * (0.6 + 0.4 * np.sin(tt * 0.7))
    empty = loopify(reverb(air, 1.2, 0.4)[:len(tt)], 0.5)
    write("amb_empty", empty, 0.28)
    write("amb_empty_muffled", muffled(empty), 0.12)
    # 陽台：鳥、遠處車流、機車經過、風鈴
    traffic = lp(noise(D), 250) * 1.2 + bp(noise(D), 200, 800) * 0.3
    birds = np.zeros(len(tt))
    for _ in range(14):
        at = RNG.uniform(0, D - 1)
        n = RNG.integers(2, 6)
        base = RNG.uniform(2600, 4200)
        for j in range(n):
            d = RNG.uniform(0.05, 0.12)
            seg = t(d)
            f = base * (1 + 0.4 * np.sin(np.pi * seg / d)) * RNG.uniform(0.9, 1.1)
            chirp = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.sin(np.pi * seg / d) ** 2
            i = int((at + j * RNG.uniform(0.1, 0.18)) * SR)
            birds[i:i + len(chirp)] += chirp[:max(0, len(birds) - i)] * 0.5
    scooter = np.zeros(len(tt))
    for at in (2.5, 8.0):
        d = 3.0
        seg = t(d)
        f = 95 + 25 * np.sin(np.pi * seg / d) + 10 * np.sin(seg * 7)
        eng = signal.sawtooth(2 * np.pi * np.cumsum(f) / SR)
        eng = bp(eng, 100, 1600) * np.sin(np.pi * seg / d) ** 2
        i = int(at * SR)
        scooter[i:i + len(eng)] += eng[:max(0, len(scooter) - i)] * 0.5
    chime = np.zeros(len(tt))
    notes = [1568, 1760, 2093, 2349, 2637]
    for _ in range(9):
        at = RNG.uniform(0, D - 2)
        f = notes[RNG.integers(0, len(notes))]
        r = ring([f, f * 2.76, f * 5.4], 2.0, 1.6, [1, 0.3, 0.12])
        i = int(at * SR)
        chime[i:i + len(r)] += r[:max(0, len(chime) - i)] * 0.35
    balcony = loopify(traffic * 0.5 + birds + scooter * 0.6 + chime, 0.6)
    write("amb_balcony", balcony, 0.45)
    write("amb_balcony_muffled", muffled(balcony, 700, 0.6), 0.22)
    # 玄關：樓梯間、遠處鄰居關門
    stair = reverb(lp(noise(D), 220) * 0.5, 1.5, 0.5)[:len(tt)]
    far_door = reverb(place(D, thump(70, 0.5, 0.2, 0.6) * 0.25, 6.3), 1.6, 0.6)[:len(tt)]
    foyer = loopify(stair + far_door, 0.5)
    write("amb_foyer", foyer, 0.25)
    write("amb_foyer_muffled", muffled(foyer), 0.12)
    # 貨車：柴油怠速
    D2 = 6.0
    t2 = t(D2)
    f = 31 + 0.6 * np.sin(t2 * 1.3)
    ph = 2 * np.pi * np.cumsum(f) / SR
    eng = (np.sin(ph) + 0.5 * np.sin(2 * ph) + 0.35 * np.sin(3 * ph)) * (0.8 + 0.2 * (np.sin(ph * 0.5) > 0))
    eng = lp(eng + lp(noise(D2), 150) * 0.6, 400)
    street = bp(noise(D2), 200, 1500) * 0.08
    truck = loopify(eng * 0.7 + street, 0.4)
    write("amb_truck", truck, 0.38)
    write("amb_truck_muffled", muffled(truck), 0.2)


def alarm():
    D = 2.0
    tt = t(D)
    out = np.zeros(len(tt))
    for k in range(4):
        at = k * 0.16
        seg = t(0.1)
        b = np.sign(np.sin(2 * np.pi * 2730 * seg)) * 0.6 + np.sin(2 * np.pi * 2730 * seg) * 0.4
        b *= np.minimum(1, seg * 400) * np.minimum(1, (0.1 - seg) * 400)
        i = int(at * SR)
        out[i:i + len(b)] += b
    write("alarm_loop", out, 0.5)
    write("alarm_muffled", muffled(out, 900, 0.5), 0.25)


def packing():
    tt = t(1.6)
    wh = bp(noise(1.6), 200, 3000) * np.sin(np.pi * tt / 1.6) ** 2 * (0.5 + 0.5 * tt / 1.6)
    suck = np.sin(2 * np.pi * np.cumsum(400 - 300 * tt / 1.6) / SR) * np.sin(np.pi * tt / 1.6) * 0.2
    x = mix(2.2, [(wh + suck, 0.0, 1), (thump(70, 0.6, 0.3, 0.8), 1.45, 0.9)])
    write("room_pack", reverb(x, 0.6, 0.2), 0.75)
    x = mix(2.2, [(thump(70, 0.5, 0.3, 0.8), 0.0, 0.6), (bp(noise(1.6), 200, 3000) * np.sin(np.pi * tt / 1.6) ** 2, 0.2, 0.8)])
    write("room_unpack", x, 0.6)
    tt = t(1.0)
    x = mix(1.3, [(thump(45, 0.8, 0.1, 1.0), 0.0, 1), (rattle(0.6, 25, 300, 3), 0.1, 0.4)])
    write("seal_thud", x, 0.8)


def truck_end():
    D = 6.0
    tt = t(D)
    f = np.where(tt < 1.2, 20 + tt * 15, 40 + 6 * np.sin(tt * 1.2) + (tt - 1.2) * 3)
    ph = 2 * np.pi * np.cumsum(f) / SR
    eng = np.sin(ph) + 0.5 * np.sin(2 * ph) + 0.3 * np.sin(3 * ph)
    crank = (tt < 1.2) * (np.sin(2 * np.pi * 9 * tt) > 0) * 0.5
    x = lp(eng * (0.3 + 0.7 * np.minimum(1, tt / 1.5)) + crank * lp(noise(D), 300), 600) * np.minimum(1, (D - tt) / 1.5)
    write("engine_start", x, 0.8)
    roll = rattle(1.4, 40, 900, 0.3) * 0.8 + bp(noise(1.4), 200, 1500) * 0.3
    write("truck_door", mix(1.8, [(roll * np.minimum(1, t(1.4) * 8), 0.0, 1), (thump(60, 0.6, 0.6, 1.0), 1.35, 1.2)]), 0.8)


def music():
    """溫和的鋼琴＋音樂盒小品（標題與點交單共用），D 大調，約 32 秒可循環。"""
    bpm = 76
    beat = 60 / bpm
    bars = 10
    D = bars * 4 * beat
    out = np.zeros(int((D + 3) * SR))

    def note(midi):
        return 440 * 2 ** ((midi - 69) / 12)

    def piano(f, dur, vel=0.5):
        tt = t(dur)
        x = np.zeros(len(tt))
        for h, a in ((1, 1.0), (2, 0.45), (3, 0.22), (4, 0.12), (5, 0.06)):
            x += a * np.sin(2 * np.pi * f * h * tt * (1 + 0.0004 * h * h)) * np.exp(-tt * (1.6 + h * 0.8))
        x *= np.minimum(1, tt * 300)
        return x * vel

    def box(f, dur=1.8, vel=0.3):
        tt = t(dur)
        return (np.sin(2 * np.pi * f * tt) + 0.25 * np.sin(2 * np.pi * f * 4.1 * tt) * np.exp(-tt * 6)) * np.exp(-tt * 2.2) * vel

    prog = [(62, [50, 57, 62, 66]), (59, [47, 54, 59, 62]), (55, [43, 50, 55, 59]), (57, [45, 52, 57, 61]),
            (62, [50, 57, 62, 66]), (54, [42, 49, 54, 57]), (55, [43, 50, 55, 59]), (57, [45, 52, 57, 61]),
            (55, [43, 50, 55, 59]), (57, [45, 52, 57, 62])]
    melody = [[78, None, 76, 74], [74, None, 71, 73], [74, 76, 78, None], [76, None, None, 73],
              [78, None, 81, 78], [76, 74, 73, None], [71, 74, 79, 78], [76, None, 73, None],
              [74, 76, 78, 79], [78, None, None, None]]
    for b, (root, chord) in enumerate(prog):
        t0 = b * 4 * beat
        for k, m in enumerate(chord):
            x = piano(note(m), 3.5, 0.18)
            i = int((t0 + k * 0.5 * beat) * SR)
            out[i:i + len(x)] += x
        x = piano(note(root - 12), 4.0, 0.25)
        i = int(t0 * SR)
        out[i:i + len(x)] += x
        for k, m in enumerate(melody[b]):
            if m is None:
                continue
            x = box(note(m), 2.0, 0.22) + piano(note(m), 2.0, 0.12)
            i = int((t0 + k * beat) * SR)
            out[i:i + len(x)] += x
    out = reverb(out, 2.2, 0.35, 5000)
    n = int(D * SR)
    tail = out[n:n + int(2.5 * SR)]
    body = out[:n].copy()
    body[:len(tail)] += tail
    write("music_home", body, 0.6)


if __name__ == "__main__":
    steps()
    handling()
    plates()
    doors()
    dolly()
    radio()
    ambiences()
    alarm()
    packing()
    truck_end()
    music()
