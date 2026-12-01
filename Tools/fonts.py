#!/usr/bin/env python3
"""把 Noto Sans TC 與霞鶩文楷 TC（皆 SIL OFL 1.1）裁成遊戲實際用到的字，放進 Resources/Fonts。

  python3 Tools/fonts.py

改了程式裡的中文字串之後要重跑（WebGL 沒有系統字型可以退回，缺字會變空白）。
"""
import os
import re
import shutil
import sys

from fontTools import subset
from fontTools.ttLib import TTFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Tools", "FontSrc")
OUT = os.path.join(ROOT, "Assets", "_MoveOut", "Resources", "Fonts")
SCAN = [os.path.join(ROOT, "Assets", "_MoveOut", "Scripts")]
FONTS = {
    "MO-Sans.ttf": "NotoSansTC-Regular.ttf",
    "MO-Hand.ttf": "LXGWWenKaiTC-Medium.ttf",
}

BASE = "".join(chr(c) for c in range(0x20, 0x7F))
BASE += "".join(chr(c) for c in range(0xA0, 0x100))
BASE += "".join(chr(c) for c in range(0x2010, 0x2070))
BASE += "←↑→↓▲▶▼◀●○◆◇■□★☆♪✓✔▸Ⅱ×÷－＋～：；，。、！？「」『』（）【】《》〈〉…—·・"
BASE += "".join(chr(c) for c in range(0x3000, 0x3040))
BASE += "".join(chr(c) for c in range(0xFF01, 0xFF5F))
BASE += "零一二三四五六七八九十百千萬兩"


def collect():
    chars = set(BASE)
    for d in SCAN:
        for dp, _, fs in os.walk(d):
            for f in fs:
                if f.endswith(".cs"):
                    with open(os.path.join(dp, f), encoding="utf-8") as fh:
                        chars.update(c for c in fh.read() if ord(c) > 0x7F)
    return chars


def main():
    os.makedirs(OUT, exist_ok=True)
    chars = collect()
    text = "".join(sorted(chars))
    for out, src in FONTS.items():
        sp = os.path.join(SRC, src)
        opts = subset.Options()
        opts.layout_features = ["*"]
        opts.name_IDs = ["*"]
        opts.notdef_outline = True
        opts.glyph_names = False
        font = TTFont(sp)
        cmap = font.getBestCmap()
        missing = [c for c in text if ord(c) not in cmap and c not in "\n\r\t"]
        s = subset.Subsetter(opts)
        s.populate(text=text)
        s.subset(font)
        dst = os.path.join(OUT, out)
        font.save(dst)
        print(f"{out}: {len(text)} chars, {os.path.getsize(dst) // 1024} KB, missing {len(missing)}: {''.join(missing[:60])}")
    for lic in ("OFL.txt", "OFL-LXGWWenKaiTC.txt"):
        shutil.copy(os.path.join(SRC, lic), os.path.join(OUT, lic.replace(".txt", ".license.txt")))


if __name__ == "__main__":
    main()
