#!/usr/bin/env python3
"""Builds the body of the monthly dependency-update issue.

Usage:
  python3 tools/monthly_deps_issue.py --month 2026-01 \
      --nuget nuget-outdated.md --libraw libraw-upstream.md --out issue.md
"""
import argparse
import pathlib

TEMPLATE = """# 月度依赖更新 {month}

每月 1 日自动生成的依赖更新清单（`.github/workflows/monthly-deps.yml`）。完成后勾选并关闭本 Issue。

## 本月检查结果

### LibRaw 上游

{libraw}

### NuGet / GitHub Actions

- Dependabot 的月度 PR（nuget 与 github-actions）会自动打开，请审阅并合并。
- `dotnet list package --outdated` 输出：

{nuget}

## 更新清单

- [ ] 审阅并合并 Dependabot 的 NuGet / GitHub Actions PR（或手动升级过期包）
- [ ] 若 LibRaw 上游有新的月度快照：更新 `.github/workflows/raw23.yml` 的 `LIBRAW_COMMIT`（及 `BUILD-INFO.txt` / 文档中的版本与 commit），运行 `build-raw23` workflow，把 `raw23_bridge.dll`、`COPYRIGHT`、`LICENSE.LGPL`、`LICENSE.CDDL`、`BUILD-INFO.txt` 更新到 `src/QuickLook.Plugin.PhotoExifPreview/native/raw23/` 并提交
- [ ] 检查原生运行库：`Sdcb.LibRaw.runtime.win64`（LibRaw 0.21.1）、`FileOnQ.Imaging.Heif`（libheif / libde265 / dav1d）是否有新版
- [ ] 检查 .NET SDK（`global.json`）与 QuickLook.Common 版本
- [ ] 运行 `dotnet test`（当前 301 项）与 `./packaging/pack.sh`，确认通过
- [ ] 依赖或功能有变化时按 `tools/release.py` 发布新版本，并同步 README / SUPPORT / ROADMAP / TESTING
"""


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--month", required=True)
    parser.add_argument("--nuget", default="")
    parser.add_argument("--libraw", default="")
    parser.add_argument("--out", required=True)
    args = parser.parse_args()

    def read(path: str) -> str:
        if not path:
            return "（未生成）"
        p = pathlib.Path(path)
        return p.read_text(encoding="utf-8", errors="replace").strip() if p.exists() else "（未生成）"

    body = TEMPLATE.format(month=args.month, libraw=read(args.libraw), nuget=read(args.nuget))
    pathlib.Path(args.out).write_text(body, encoding="utf-8")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
