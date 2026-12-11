# FormulaSnip · 截图公式转 LaTeX

离线 Windows 截图公式 OCR，单 EXE 内置模型，识别后自动复制 LaTeX。

**作者：Ningwei (@JuneoXIE) 与 OpenAI Codex 协作开发。** 用户提出需求和测试反馈，OpenAI Codex 协助设计、实现、排错与打包。本仓库由 [@JuneoXIE](https://github.com/JuneoXIE) 维护，不是 OpenAI 官方产品。

## 下载与运行

**[下载当前 Windows 版本](https://github.com/JuneoXIE/FormulaSnip/releases/latest)** · Windows 10/11 x64。

1. 下载 Release 中的 **FormulaSnip.exe** 即可运行，无需安装 Python、.NET 或下载模型。
2. 按 **Ctrl+M** 框选公式；Esc／右键取消。快捷键可在托盘设置中修改。
3. 结果窗显示 LaTeX 源码并自动复制，可拖动、缩放、滚动。

## 功能与范围

- 本地离线识别，不上传屏幕，不保存 OCR 历史。
- 内置 Pix2Text-MFR-1.5、CPU ONNX Runtime 与自包含运行环境；单 EXE 约 160 MiB。
- 推理使用两条 intra-op CPU 线程；识别子进程结束后释放模型，待机不加载模型。
- 超时、空白、超长公式会提示，不复制截断结果。

## 从源码构建

需要 Windows .NET 10 SDK；用户运行成品不需要安装 SDK：
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File source/build.ps1
```
构建脚本下载固定版本模型并校验 SHA256，最终文件位于 `source/build/FormulaSnip.exe`。模型与运行库的大文件放在 Release，不提交到 Git 历史。

## 使用说明与验证边界

Ryzen 9 8945HS／16GB 本机五个标准公式样例总耗时约 2.7–3.2 秒；识别子进程工作集峰值约 244 MiB，待机约 108 MiB。数据仅供参考，复杂公式和手写仍需核对。混合 DPI 多屏真实框选尚未实机验证。运行时会释放必要原生运行库缓存，模型与截图临时目录在正常完成／取消／退出后清理。

详细说明见 [使用说明](docs/使用说明.txt)。这是截至 **2026-12-11** 的现有版本公开归档，本次发布未改动应用功能或重新编译 exe。

## License

原项目自编代码采用 **MIT**，详见 [LICENSE](LICENSE)。第三方模型、引擎及运行库保留各自许可证，不能据此统一重新授权。

模型 [Pix2Text-MFR-1.5](https://huggingface.co/breezedeus/pix2text-mfr-1.5) 标注 MIT，ONNX Runtime 与 .NET 等许可详见 `licenses/`；微软 VC Runtime 使用微软单独条款。模型版本与哈希见 `source/model-provenance.json`。

## 作者与协作

- **Ningwei / [JuneoXIE](https://github.com/JuneoXIE)**：需求、反馈、项目所有者与维护者。
- **OpenAI Codex**：协作开发助手。

欢迎通过 Issues 反馈可复现问题；请勿上传 API Key、个人文档或其他敏感信息。
