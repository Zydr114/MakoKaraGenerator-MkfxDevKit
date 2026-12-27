#!/usr/bin/env python3
"""同步 App 的 SDK 专题与示例，保留 DevKit 独立维护的编写经验和 CLI 文档。"""
from __future__ import annotations

import argparse
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parent.parent
SOURCE = ROOT / "deps" / "MakoKaraGenerator-App" / "docs" / "style-reference"
OUT_DIR = ROOT / "skills" / "mkfx-v2-authoring" / "references"

# 仅同步作者参考。09、10 和其他 DevKit 专属文件不由 App 覆盖。
TOPICS = (
    "README.md",
    "script-sdk-v2.md",
    "01-manifest-and-basics.md",
    "02-lifecycle-and-frame.md",
    "03-text-geometry-style-and-exit.md",
    "04-timeline-particles-visuals-svg.md",
    "05-image-graph-shader-material.md",
    "06-audio-and-media-features.md",
    "07-limits-and-diagnostics.md",
    "08-api-signature-index.md",
)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="只检查差异，不写文件")
    args = parser.parse_args()

    missing = [name for name in TOPICS if not (SOURCE / name).is_file()]
    if missing:
        print(f"App 子模块缺少 SDK 文档 {', '.join(missing)}", file=sys.stderr)
        return 1

    guides = {path.name for path in SOURCE.glob("guide-*.md")}
    stale = {path.name for path in OUT_DIR.glob("guide-*.md")} - guides
    if stale:
        print(f"请核对 App 中已移除或改名的示例 {', '.join(sorted(stale))}", file=sys.stderr)
        return 1

    changed = 0
    for name in (*TOPICS, *sorted(guides)):
        target = OUT_DIR / name
        content = (SOURCE / name).read_text(encoding="utf-8").replace(
            "](../../backend/", "](../../../deps/MakoKaraGenerator-App/backend/"
        )
        if target.is_file() and target.read_text(encoding="utf-8") == content:
            continue
        changed += 1
        print(f"{'有差异' if args.check else '更新'} {target.relative_to(ROOT)}")
        if not args.check:
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_text(content, encoding="utf-8")

    print(f"检查了 {len(TOPICS) + len(guides)} 份 SDK 文档，发现 {changed} 处文件差异。")
    return 1 if args.check and changed else 0


if __name__ == "__main__":
    sys.exit(main())
