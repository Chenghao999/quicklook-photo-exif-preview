# 测试计划 · Audio Pro

[English](TESTING.md) | **简体中文**

## 1. 已验证内容

- `tests/MediaPreview.Tests`（共享 MediaPreview.Core）：格式分类、`.ts` / `.mts` 传输流保护、扩展名集合不重叠、29 种语言翻译块与语言检测——每次 CI（Ubuntu 与 Windows）全部通过。
- 两个插件工程均可用 .NET 8 SDK 构建（net462 WPF 交叉编译），并在 Windows CI 上打包为 `.qlplugin`。

## 2. 测试级别

| 级别 | 位置 | 内容 |
| --- | --- | --- |
| T0 | CI（Ubuntu + Windows） | `dotnet test` 运行 PhotoExifPreview.Tests 与 MediaPreview.Tests；`packaging/pack.sh --plugin video/audio` |
| T1 | Windows 手动 | 安装 `.qlplugin`，预览一个已声明格式，确认占位面板与标题 |
| T2 | Windows 手动 | 格式矩阵：各容器类别抽样，确认显示占位页；未声明文件交还 QuickLook |
| T3 | Windows 手动 | 多语言：简体 / 繁體 / English 界面，其他 QuickLook 语言合理回退 |
| T4 | Windows 手动 | 健壮性：文件缺失 / 重命名、只读位置、TypeScript `.ts` 文件不被误抢 |

## 3. T1 — Windows 冒烟测试

1. 在 QuickLook 插件面板安装 `QuickLook.Plugin.AudioPro-0.1.0-beta.1.qlplugin` 并重启 QuickLook。
2. 在资源管理器选中一个音频文件按空格。
3. 预期：显示 Audio Pro 标题、本地化标语、文件名与“开发中，功能即将加入”；不崩溃。
4. 按 Esc，再试一个未声明格式（应由 QuickLook 自带查看器打开）。

## 4. T2 — 格式矩阵

[支持说明](SUPPORT.zh-CN.md) 列出的每个类别各选一个样本。测试版阶段所有已声明文件都显示占位面板。

## 5. T3 — 多语言检查

- `Translations.config` 包含 QuickLook 全部 29 种语言块；测试覆盖简体中文、繁體中文、English 与德语。
- Windows 显示语言决定界面语言；中文 Windows 下宿主线程为英文时仍由 `UiLanguageDetector` 回退到中文。

## 6. T4 — 健壮性与回归

- 含 TypeScript 源码的 `.ts` 文件不得被接管。
- `.lrv` 仍由 Photo Pro 处理。
- 卸载 Photo Pro 或 Audio Pro 不影响另一个插件。

## 7. 缺陷报告模板

请注明插件版本、QuickLook 版本、Windows 版本、文件扩展名 / 容器、预期与实际现象，并附截图。

## 8. 发布回归清单

- [ ] `dotnet test tests/PhotoExifPreview.Tests` 与 `tests/MediaPreview.Tests` 通过
- [ ] `./packaging/pack.sh --plugin photo|video|audio` 生成安装包
- [ ] Windows 冒烟测试（T1）与多语言（T3）通过
- [ ] 发布说明包含校验和与升级说明

## 9. 样片收集计划（社区）

只分享自己拥有且有权公开的文件，移除 GPS / 个人元数据；不要把样片提交进仓库。
