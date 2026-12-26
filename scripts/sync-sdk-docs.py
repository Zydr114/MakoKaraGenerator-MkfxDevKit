#!/usr/bin/env python3
"""将 Submodule 中的 script-sdk-v2.md 按专题切分为 Skill 按需参考文档。

避免 Agent 一次性加载 167KB 大文档塞爆上下文；每当升级 deps/MakoKaraGenerator-App 后，
运行本脚本即可零漂移同步 skills/mkfx-v2-authoring/references/。
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SOURCE = ROOT / "deps" / "MakoKaraGenerator-App" / "docs" / "style-reference" / "script-sdk-v2.md"
OUT_DIR = ROOT / "skills" / "mkfx-v2-authoring" / "references"

GROUPS: list[tuple[str, str, list[int]]] = [
    ("01-manifest-and-basics.md", "SDK v2 快速开始、时间/坐标/颜色、包清单、能力与参数", [1, 2, 3, 4]),
    ("02-lifecycle-and-frame.md", "SDK v2 入口生命周期、准备数据与当前帧", [5, 6]),
    ("03-text-geometry-style-and-exit.md", "SDK v2 几何/注音、文字变换/网格、样式外观、图绑定与行退场", [7, 8, 9, 10, 11]),
    ("04-timeline-particles-visuals-svg.md", "SDK v2 时间线、粒子计划、晚期绘制与图片/SVG 资源", [12, 13, 14, 15]),
    ("05-image-graph-shader-material.md", "SDK v2 图效果（ImageGraph）、SkSL 着色器与材质包格式", [16]),
    ("06-audio-and-media-features.md", "SDK v2 音频分析与背景媒体特征", [17]),
    ("07-limits-and-diagnostics.md", "SDK v2 规模上限、纯度分析诊断与常见运行错误", [18, 19]),
    ("08-api-signature-index.md", "SDK v2 完整类型与成员签名速查（建议按类型名 grep 查阅）", [20, 21]),
]

SECTION_RE = re.compile(r"^## (\d+)\.\s+(.*)$")
SUBSECTION_RE = re.compile(r"^### (20\.\d+\s+.*)$")
TYPE_RE = re.compile(r"^#### ([A-Za-z0-9_.<>`]+)\s*$")


def build_signature_index(section_lines: list[str]) -> str:
    """从第 20 节自动提取按分类分组的精确类型名速览，便于先查类名再按名 grep。"""
    groups: list[tuple[str, list[str]]] = []
    current_title: str | None = None
    current_types: list[str] = []

    for line in section_lines:
        sub_match = SUBSECTION_RE.match(line.strip())
        if sub_match:
            if current_title is not None and current_types:
                groups.append((current_title, current_types))
            current_title = sub_match.group(1)
            current_types = []
            continue

        type_match = TYPE_RE.match(line.strip())
        if type_match and current_title is not None:
            current_types.append(type_match.group(1).strip("`"))

    if current_title is not None and current_types:
        groups.append((current_title, current_types))

    if not groups:
        return ""

    out = [
        "## 快速类型名索引（先查准确类名，再按 `#### <类名>` grep）\n\n",
    ]
    for title, types in groups:
        joined = "、".join(f"`{t}`" for t in types)
        out.append(f"- **{title}**：{joined}\n")
    out.append("\n---\n\n")
    return "".join(out)


def main() -> int:
    if not SOURCE.is_file():
        print(f"找不到源文档：{SOURCE}", file=sys.stderr)
        return 1

    lines = SOURCE.read_text(encoding="utf-8").splitlines(keepends=True)
    header_meta = "".join(lines[:6]).strip()

    sections: dict[int, list[str]] = {}
    current_num: int | None = None
    for line in lines:
        match = SECTION_RE.match(line)
        if match:
            current_num = int(match.group(1))
            sections[current_num] = [line]
        elif current_num is not None:
            sections[current_num].append(line)

    OUT_DIR.mkdir(parents=True, exist_ok=True)
    for manual in sorted([*SOURCE.parent.glob("sdk-v2-p*-manual.md"), *SOURCE.parent.glob("sdk-v2-p*-api.md")]):
        guide = manual.read_text(encoding="utf-8").replace("](script-sdk-v2.md)", "](08-api-signature-index.md)")
        (OUT_DIR / manual.name).write_text(guide, encoding="utf-8")
    for filename, title, nums in GROUPS:
        parts = [
            f"# {title}\n\n",
            "> 本文档由 `scripts/sync-sdk-docs.py` 自动从 `deps/MakoKaraGenerator-App/docs/style-reference/script-sdk-v2.md` 按专题同步切分。\n\n",
            "---\n\n",
        ]
        if filename == "08-api-signature-index.md" and 20 in sections:
            parts.append(build_signature_index(sections[20]))
        for num in nums:
            if num not in sections:
                print(f"警告：源文档缺少第 {num} 节", file=sys.stderr)
                continue
            section = "".join(sections[num]).rstrip()
            # 源码链接在 App 文档中相对 docs/style-reference，在这里需指向实际固定的子模块。
            parts.append(section.replace("](../../backend/", "](../../../deps/MakoKaraGenerator-App/backend/") + "\n\n")
        target = OUT_DIR / filename
        target.write_text("".join(parts).rstrip() + "\n", encoding="utf-8")
        print(f"已生成：{target.relative_to(ROOT)} ({target.stat().st_size:,} bytes)")

    print(f"同步完成（源头信息：{header_meta.splitlines()[2] if len(header_meta.splitlines()) > 2 else 'OK'}）")
    return 0


if __name__ == "__main__":
    sys.exit(main())
