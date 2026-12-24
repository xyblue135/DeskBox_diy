<div align="center">

<img src="docs/images/brand/logo-200.png" alt="DeskBox" width="80" />

# DeskBox（中文精简版）

Windows 10/11 桌面整理工具：真实文件夹驱动的文件格子，附带待办、剪贴板、搜索等小组件。

</div>

## 继承自

本分支 fork 自上游 [Tianyu199509/DeskBox](https://github.com/Tianyu199509/DeskBox) 的 **v1.6.3**，此后独立维护，当前版本 **1.6.6**。

## 新增功能

| 功能 | 说明 |
| --- | --- |
| 低调显示 | 整盒或单个图标变暗，透明度可在「设置 → 外观」调整 |
| 打入冷宫 | 单个图标标记为冷宫，自动排到列表末尾（自动排序与手动排序都生效） |
| 组内切换保持低调 | 合并组切换成员后不再丢失暗色 |
| 纯中文界面 | 只保留简体中文 |
| 自有更新渠道 | 更新检查绑定本仓库，不再追随上游 |
| 未签名发布流水线 | 自带 CI / Release 工作流，安装包未签名时直接拒绝 |
| 便携模式 | 提供 `make-portable.ps1` 生成便携包，`Bump-DeskBoxVersion.ps1` 一键升版本 |

<img width="1933" height="1326" alt="xyblue20261224140501" src="https://github.com/user-attachments/assets/110dd254-7838-4460-a7ec-72b9163282ba" />



## 移除的功能

| 内容 | 规模 |
| --- | --- |
| 13 种语言包（ar/bn/de/en/es/fr/hi/ja/ko/pt/ru/tr/zh-TW） | 各自 6139 行，英文界面一并移除 |
| 反馈 / 问题上报窗口 | 940 行 |
| 设置窗口中的上游入口与外部链接 | 设置窗口合计 −1502 行 |

## 下载

- 最新安装包：[Releases](https://github.com/xyblue135/DeskBox_diy/releases/latest)
- 仅 Windows 10/11 x64；安装包未签名，首次运行需在 SmartScreen 中选择「仍要运行」

## 许可证

沿用上游：GPLv3 或商业许可，详见 [LICENSING.md](LICENSING.md)。
