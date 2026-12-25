#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""生成「斗魂棱彩」材料图标（32×32 RGBA）：确定性像素画，不依赖网络。
用法：python tools/equipment/make_material_icon.py
输出：Content/Items/Equipment/Materials/ArenaPrism.png
"""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Content" / "Items" / "Equipment" / "Materials" / "ArenaPrism.png"


def main():
    S = 32
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # 菱形水晶主体（左右对称），分段填色模拟棱彩折射
    cx = 15.5
    top, bottom = 2, 29
    left, right = 4, 27
    mid_top, mid_bottom = 8, 23

    # 外轮廓（深色描边）
    outline = (18, 16, 24, 255)
    d.polygon([(cx, top), (right, mid_top), (right, mid_bottom), (cx, bottom), (left, mid_bottom), (left, mid_top)], fill=outline)

    # 内层各切面（保留 1px 描边）
    def tri(pts, color):
        d.polygon(pts, fill=color)

    # 左半：紫 / 蓝
    tri([(cx, 3), (5, 8), (5, 23), (cx, 28), (cx, 16)], (126, 92, 255, 255))
    # 右半：青 / 粉
    tri([(cx, 3), (26, 8), (26, 23), (cx, 28), (cx, 16)], (255, 112, 196, 255))
    # 左上高光
    tri([(cx, 3), (5, 8), (cx, 16)], (186, 160, 255, 255))
    # 右上高光
    tri([(cx, 3), (26, 8), (cx, 16)], (255, 176, 232, 255))
    # 中央棱线高光
    tri([(cx - 1, 4), (cx + 1, 4), (cx + 1, 27), (cx - 1, 27)], (255, 255, 255, 235))
    # 左下暗面
    tri([(5, 23), (cx, 16), (cx, 28), (5, 23)], (74, 100, 220, 235))
    # 右下暗面
    tri([(26, 23), (cx, 16), (cx, 28), (26, 23)], (190, 68, 160, 235))
    # 底部尖端高光
    d.point((15, 28), fill=(255, 255, 255, 255))
    d.point((16, 28), fill=(255, 255, 255, 255))
    # 点缀星芒
    for x, y, c in [(9, 11, (255, 240, 180, 255)), (22, 12, (180, 240, 255, 255)), (11, 21, (200, 200, 255, 255)), (21, 21, (255, 210, 240, 255))]:
        d.point((x, y), fill=c)

    OUT.parent.mkdir(parents=True, exist_ok=True)
    img.save(OUT)
    print(f"wrote {OUT}")


if __name__ == "__main__":
    main()
