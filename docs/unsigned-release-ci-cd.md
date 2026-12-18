# DeskBox_diy 发布流水线：签名模式 vs 无签名模式（从零看懂 CI/CD）

面向不熟悉 CI/CD 的维护者，结合本仓库实际的 `.github/workflows/release.yml`、`scripts/build-fork-release.ps1` 和客户端校验代码，一步一步讲清两套模式的区别和对应命令。

---

## 1. 先搞清几个名词

| 名词 | 在本仓库里对应什么 |
| --- | --- |
| **Workflow（工作流）** | `.github/workflows/*.yml` 文件，一份自动化任务说明书 |
| **Event（触发事件）** | 什么时候跑：`push` 代码 / 推送 `v*` tag / 网页或命令行手动 `workflow_dispatch` |
| **Runner（执行机）** | GitHub 临时开的 Windows 虚拟机（`windows-latest`），跑完自动销毁 |
| **Job / Step** | 一个 Job 里按顺序执行的若干 Step（每一步是一段 shell/命令） |
| **Secrets** | 仓库设置里的加密变量，如 `CODESIGN_PFX_BASE64`，不会出现在日志里 |
| **Artifact / Release** | 构建产物；本仓库把安装包上传到 **GitHub Releases**，所有人可下载 |

仓库里现在有两条主工作流：

- **CI**（`.github/workflows/ci.yml`）：推送到 `main` 或开 PR 时自动跑。只负责“编译 + 跑测试”，**不产出安装包，也不发 Release**。
- **Release**（`.github/workflows/release.yml`）：只在**推 `v*` tag** 或**手动触发**时跑，负责“构建 AOT 零售包 → 编 Inno Setup 安装器 → 上传到 Releases”。

> 所以以前 GitHub 上没有发布版本，是因为 Release 工作流从来没被触发过（没有 tag、也没有手动跑），而且当时它缺签名 secrets 会直接报错。

---

## 2. 一条 Release 流水线的 9 个步骤

`.github/workflows/release.yml` 的 Job `release` 依次执行：

1. **Checkout**：拉取仓库代码（`fetch-depth: 0`，需要完整历史和 tag）。
2. **Setup pinned .NET SDK**：安装 `10.0.404`，并通过 `global.json` 校验版本一致。
3. **Install pinned Rust toolchain**：安装 Rust `1.96.0`（构建外壳扩展等原生组件）。
4. **Ensure Inno Setup 6**：找 `ISCC.exe`，没有就 `choco install innosetup`。
5. **Import code-signing certificate (optional)**：**签名/无签名分叉点**（见下节）。
6. **Build installer**：调用 `scripts/build-fork-release.ps1`，按第 5 步的模式决定传不传证书。
7. **Validate release metadata**：读取 `.artifacts/fork-release/win-x64/release-summary.json`，校验版本与 tag 一致（tag 触发时），以及 `summary.signed` 和实际模式一致，导出环境变量 `RELEASE_TAG` / `RELEASE_VERSION` / `INSTALLER_PATH` / `SIDECAR_PATH`。
8. **Upload release assets**：`gh release view v1.6.4` 已存在就 `gh release upload --clobber` 覆盖上传；不存在就 `gh release create v1.6.4 ... --target $GITHUB_SHA` 新建 Release（自动建 tag）。
9. （隐式）产物：`DeskBox_Setup_<version>_x64.exe` + `DeskBox_Setup_<version>_x64.exe.sha256`。

手动 `workflow_dispatch` 时 `GITHUB_REF_TYPE` 不是 `tag`，不会做 tag 名称对比，最终用 `summary.version` 生成 `RELEASE_TAG` 去创建/更新 Release。

---

## 3. 签名模式 vs 无签名模式：区别总表

| 对比项 | 签名模式（signed） | 无签名模式（unsigned，当前默认） |
| --- | --- | --- |
| 触发条件 | 同一份 `release.yml`：推 `v*` tag 或手动触发 | 完全相同 |
| 前置 Secrets | 需要 `CODESIGN_PFX_BASE64` + `CODESIGN_PFX_PASSWORD` | **两个都不配**（只配其中一个会报错，防止半配置） |
| 第 5 步行为 | 校验 base64、导入 PFX 到 `Cert:\CurrentUser\My`，检查私钥 / 未过期 / Code Signing EKU `1.3.6.1.5.5.7.3.3`；导出 `SIGNING_THUMBPRINT`、`DESKBOX_SPARSE_PUBLISHER`；写 `RELEASE_SIGNING_MODE=signed` | 写 `RELEASE_SIGNING_MODE=unsigned`、`SIGNING_THUMBPRINT=` 后直接跳过 |
| 第 6 步命令 | `.\scripts\build-fork-release.ps1 -Platform x64 -SignThumbprint $env:SIGNING_THUMBPRINT` | `.\scripts\build-fork-release.ps1 -Platform x64 -AllowUnsigned` |
| AOT 发布产物 | `publish-aot-retail.ps1` 传 `-SignThumbprint`，`Sign-DeskBoxFiles.ps1` 给所有第一方 exe/dll/msix 签名并回验 | 不传指纹，纯发布，不签任何文件 |
| Inno Setup 安装器 | 传 `/DDeskBoxUseSignTool=1` 和 `/Sdeskboxsign=...`，安装器外壳与卸载器都签名 | 传 `/DDeskBoxAllowUnsignedOutput=1`（Inno 脚本里的强制门槛，不传会 `#error` 编译失败） |
| 产物校验 | `Get-AuthenticodeSignature` 必须 `Valid`、有时间戳、证书指纹匹配；否则抛错 | 跳过签名校验，只算 SHA-256 写 `.sha256` 侧车文件 |
| `release-summary.json` | `signed: true`，`signerSubject` 为证书主题 | `signed: false`，`signerSubject: ""` |
| 第 7 步门槛 | 必须 `signed == true` | 必须 `signed == false`；若实际签了名反而报错 |
| 首次下载/运行 | SmartScreen/UAC 一般不再提示“未知发布者”（证书受信任时）；发布者显示证书主体 | SmartScreen 显示“Windows 已保护你的电脑”，UAC 显示“未知发布者”，需点“更多信息 → 仍要运行” |
| Smart App Control | 正常信任 | 开启 SAC 的机器可能直接拦截未签名程序 |

**结论：今天这份 `release.yml` 已经同时支持两种模式，靠仓库里是否存在两个 secrets 自动分流，不需要改脚本或换工作流。** 以后想启用签名，只需把证书 secrets 配回去。

---

## 4. 客户端运行时差异（无签名模式为什么还能正常用）

签名除了“发证书给 Windows 看”，本仓库还在程序内部拿它做安全校验。无签名模式下同步放开了这几处，否则应用内更新、辅助进程会互相拒绝：

1. **统一策略 `AuthenticodeTrustVerifier.IsAcceptableReleaseSignature`**
   - 接受：上游官方证书（`CN=Tianyu Zhu, C=CN` + Certum 根）；
   - 接受：任何 Windows 信任的有效签名（`WinTrustStatus == 0`，即以后 fork 用自购证书签名也能过）；
   - **新增接受**：完全未签名（无嵌入签名，`WinTrustStatus == TRUST_E_NOSIGNATURE`）→ 无签名发布模式；
   - **仍然拒绝**：签名存在但被篡改/不受信任（例如 `TRUST_E_BAD_DIGEST`）。
2. **应用内自动更新 `AppUpdateService`**
   - 下载/复用缓存/启动安装器前都走上面的策略 + **强制 SHA-256 校验**；
   - 下载地址必须落在固定 fork 仓库 `https://github.com/xyblue135/DeskBox_diy/releases/download/...`；
   - 无签名时，完整性靠“钉死的 fork Release 资产 + SHA-256”保证。
3. **独立更新器 `DeskBox.Updater`**：启动安装器前校验 SHA-256 + 同一套签名策略，因此无签名也能自动安装更新。
4. **UIAccess 热键中转 / 向管理员窗口粘贴**：`VerifyOfficialAuthenticodeSignature` 改用同一套策略，未签名的 `DeskBox.UIAccess.exe` 与宿主 `DeskBox.exe` 不再互相拒绝。
5. **桌面右键菜单（Sparse MSIX）**：`DirectShellSparsePackageRegistrar` 放行未签名的 `DeskBox.Shell.msix`。但 Windows 对未签名 Sparse 包注册仍可能要求开发者模式/侧载策略，注册失败会记录日志并正常跳过，不影响格子内部右键。
6. **诊断状态**：仍会把可执行文件如实标记为 `Unsigned`，只是不再用来拦截。

安全边界提醒：无签名模式下，能改写你 GitHub 仓库 Release/SHA-256 的人就能推送更新；本仓库是你个人 fork，这个信任边界等价于你的 GitHub 账号安全。

---

## 5. 命令对照（可直接复制）

### 5.1 发布：触发流水线（两种模式一模一样）

方式 A：手动触发（推荐，不依赖本地 tag）

```bash
gh workflow run release.yml -R xyblue135/DeskBox_diy --ref main
```

方式 B：推 tag 触发（tag 必须等于 `v` + `src/Directory.Build.props` 里的 `<Version>`，当前 `1.6.4` → `v1.6.4`）

```bash
git tag v1.6.4
git push origin v1.6.4
```

查看与排错：

```bash
gh run list -R xyblue135/DeskBox_diy --workflow release.yml -L 5
gh run watch <run-id> -R xyblue135/DeskBox_diy
gh run view <run-id> -R xyblue135/DeskBox_diy --log-failed
gh release view v1.6.4 -R xyblue135/DeskBox_diy
```

### 5.2 配置/移除签名 Secrets（只影响签名模式）

```bash
# 1) 在 PowerShell 里把 PFX 转成单行 base64 文本文件
[Convert]::ToBase64String([IO.File]::ReadAllBytes("C:\path\to\codesign.pfx")) | Set-Content -NoNewline .\codesign.pfx.b64

# 2) 写入仓库 secrets（两个都要；只设一个流水线会报错）
gh secret set CODESIGN_PFX_BASE64 -R xyblue135/DeskBox_diy < .\codesign.pfx.b64
gh secret set CODESIGN_PFX_PASSWORD -R xyblue135/DeskBox_diy

# 确认
gh secret list -R xyblue135/DeskBox_diy

# 切回无签名模式：删掉两个 secret 即可
gh secret delete CODESIGN_PFX_BASE64 -R xyblue135/DeskBox_diy
gh secret delete CODESIGN_PFX_PASSWORD -R xyblue135/DeskBox_diy
```

### 5.3 本地构建（不走 GitHub Actions 时）

签名（证书要已导入 `Cert:\CurrentUser\My`，传 40 位证书指纹）：

```powershell
.\scripts\build-fork-release.ps1 -Platform x64 -SignThumbprint "ABCD...40位...EF"
```

无签名：

```powershell
.\scripts\build-fork-release.ps1 -Platform x64 -AllowUnsigned
```

两者都会跑到 `scripts/publish-aot-retail.ps1`（Native AOT 零售发布）和 `ISCC.exe`（Inno Setup 安装器），需要本机有 .NET SDK 10.0.404、Rust 1.96.0、Inno Setup 6。产物在 `.artifacts\fork-release\win-x64\`。

### 5.4 下载与校验

```bash
# 下载 Release 资产
gh release download v1.6.4 -R xyblue135/DeskBox_diy

# PowerShell 校验 SHA-256
Get-FileHash .\DeskBox_Setup_1.6.4_x64.exe -Algorithm SHA256
Get-Content .\DeskBox_Setup_1.6.4_x64.exe.sha256

# CMD 校验 SHA-256
certutil -hashfile DeskBox_Setup_1.6.4_x64.exe SHA256

# 看有没有 Authenticode 签名
Get-AuthenticodeSignature .\DeskBox_Setup_1.6.4_x64.exe | Format-List Status, StatusMessage, SignerCertificate
# 无签名模式会显示 Status : NotSigned；签名模式显示 Valid
```

---

## 6. 从改代码到发布的完整流程（一步一步）

1. 改代码，本地编译 + 跑测试（CI 的 Debug 验证命令）：
   ```bash
   dotnet build tests/DeskBox.Tests/DeskBox.Tests.csproj -c Debug -p:Platform=x64 -p:RuntimeIdentifier=win-x64 --no-restore -v:m
   dotnet test tests/DeskBox.Tests/DeskBox.Tests.csproj -c Debug -p:Platform=x64 -p:RuntimeIdentifier=win-x64 --no-restore --no-build -v:q
   ```
2. `git add -A` → `git commit` → `git push origin main`。推送后 **CI 工作流**自动在 GitHub 上重新编译 + 跑全量测试（大约 25~30 分钟）。
3. 版本号确认：要发 1.6.4，就确认 `src/Directory.Build.props` 是 `1.6.4`，`installer/*.iss`、`app.manifest` 等一致（流水线里的 `Test-DeskBoxDirectReleaseConsistency.ps1` 会硬校验不一致会失败）。
4. 触发 **Release 工作流**：`gh workflow run release.yml -R xyblue135/DeskBox_diy --ref main`（或推 `v1.6.4` tag）。
5. 等待流水线完成：第 5 步看日志是 `RELEASE_SIGNING_MODE=unsigned` 还是 `signed`，第 7 步确认 `signed` 与模式一致，第 8 步创建 Release。
6. 打开 `https://github.com/xyblue135/DeskBox_diy/releases` 下载 `DeskBox_Setup_1.6.4_x64.exe` 和 `.sha256`。
7. 安装：无签名版首次运行若弹 SmartScreen → “更多信息” → “仍要运行”；UAC 显示“未知发布者”点“是”。
8. 后续版本：重复 1、2、4 步；如果已存在同名 Release，流水线会 `--clobber` 覆盖资产，不会新建重复 Release。

---

## 7. 常见坑

- **tag 和版本号不一致**：推 `v1.6.5` 但 `Directory.Build.props` 还是 `1.6.4`，Validate 步骤直接抛错。手动 `workflow_dispatch` 不检查 tag 名，但仍按 `summary.version` 建 tag/Release。
- **只配了一个 secret**：第 5 步故意报错，避免“以为签了名实际没签”或“以为没签实际半配置”。要么两个都配，要么都删。
- **证书不满足要求**：必须有私钥、Code Signing EKU、未过期，否则导入步骤抛错。普通受信任 CA 的代码签名证书即可；自签证书不代表受信任发布者，SmartScreen 仍可能警告，客户端签名校验取决于根证书是否被本机信任。
- **无签名版被 Smart App Control 拦**：SAC 开启（强制模式）时未签名二进制可能被系统直接阻止，这与代码无关；此时只能签名发布或关闭 SAC（关闭后无法轻易重新开启）。
- **桌面右键菜单**：无签名 Sparse MSIX 注册可能被 Windows 侧载策略拒绝（日志里是 expected environment error），属已知降级，不影响核心功能。
- **无签名模式下完整性靠 SHA-256**：`gh release upload --clobber` 覆盖同名资产后，更新器会按最新 manifest 里的 SHA-256 校验；不要手动替换 Release 里的 exe 而不更新对应的 `.sha256` 与 Release 元数据。

---

## 8. 相关文件索引

| 文件 | 作用 |
| --- | --- |
| `.github/workflows/release.yml` | Release 流水线（签名/无签名自动分流、上传 Release） |
| `.github/workflows/ci.yml` | 推送 main/PR 时的编译 + 测试流水线（不发布） |
| `scripts/build-fork-release.ps1` | 本地/CI 公用发布脚本：AOT 发布 + Inno 安装器 + 可选签名 |
| `scripts/publish-aot-retail.ps1` | Native AOT 零售发布；传 `-SignThumbprint` 时调用 `Sign-DeskBoxFiles.ps1` |
| `scripts/Test-DeskBoxDirectReleaseConsistency.ps1` | 发布前校验各文件版本号一致 |
| `src/DeskBox/Platform/AuthenticodeTrustVerifier.cs` | `IsAcceptableReleaseSignature` 统一签名接受策略 |
| `src/DeskBox/Services/AppUpdateService.cs` | 应用内更新下载/启动前校验（SHA-256 + 签名策略） |
| `src/DeskBox.Updater/Program.cs` | 独立更新器启动安装器前校验 |
| `src/DeskBox/Platform/UIAccessPlatformInterop.cs` | UIAccess 辅助程序信任校验 |
| `src/DeskBox/Services/ShellIntegration/DirectShellSparsePackageRegistrar.cs` | 桌面右键 Sparse MSIX 注册 |
