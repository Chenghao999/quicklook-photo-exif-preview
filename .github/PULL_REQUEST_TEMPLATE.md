## What changed and why

<!-- Describe the change and link the related issue (e.g. Fixes #123). -->
<!-- 说明改了什么、为什么改，并关联对应 issue。 -->

## How it was verified

<!-- Commands and results, e.g. `dotnet test ...`, CLI output, `./packaging/pack.sh`. -->
<!-- 写明运行了哪些命令与结果。 -->

- [ ] `dotnet test tests/PhotoExifPreview.Tests/PhotoExifPreview.Tests.csproj` passes / 全部通过
- [ ] New or updated unit tests added for logic changes / 逻辑改动已新增或更新单元测试
- [ ] `./packaging/pack.sh` succeeds / 打包成功
- [ ] Tested on Windows (required for UI or native-library changes) — describe below / 已在 Windows 实测（界面或原生库改动必填）

Windows verification notes / Windows 实测说明:

## Conditions checklist (see CONTRIBUTING.md · 参与贡献指南)

- [ ] One topic per pull request; no unrelated refactoring / 一个 PR 只做一件事
- [ ] No network calls, telemetry or online dependencies / 无网络请求、遥测或在线依赖
- [ ] Original photo files are never modified (ratings go to `.xmp` sidecar) / 不修改原始照片文件
- [ ] No version bumps, release artifacts, `bin/` / `obj/` or `*.local.md` / 不改版本号，不提交发布产物与本地笔记
- [ ] English and Chinese docs updated together if needed / 如需改文档，中英文已同步更新
- [ ] New UI strings covered in 简体中文、繁體中文 and English (with Traditional mapping) / 新文案已覆盖三语与简繁映射
- [ ] Place-name data changes follow `CONTRIBUTING.md` §5 and update `THIRD-PARTY-NOTICES.md` if needed / 地名数据改动符合第 5 节并更新第三方说明
- [ ] No binaries, sample photos or personal data included, and contribution is licensed under GPL-3.0 / 不含二进制、样片和个人数据，贡献以 GPL-3.0 授权

## Screenshots / 截图

<!-- For visible UI changes. / 界面可见的改动请附图。 -->
