# 云墨研题 CloudmoreEMH

> CloudmoreExamMistakeHelper · 让每一道错题都有回响。

云墨研题是一款面向小学到高中的本地错题整理、费曼复习与快速组卷工具。界面与底层沿用 CloudmoreRoute 的 WinUI 3 / Windows App SDK 架构，所有数据保存在本机，不上传网络。

当前版本：**v1.0.2**

## GitHub

- 组织仓库：<https://github.com/CloudmoreStudio/CloudmoreEMH>（Private）
- 本机已配置 GitHub CLI（账号 `shumouya`）、代理和 `origin` 远程。
- 已启用 `.githooks/post-commit`：每次本地提交后自动推送到 `origin/main`。
- 一键构建、签名、生成固定成品文件夹并提交推送：`build-and-push.ps1`。

```powershell
.\build-and-push.ps1 -Part patch
```

## 交付形式与 SmartScreen

从 v1.0.2 起成品固定输出为文件夹，例如：

```text
F:\CloudmoreStudio\CloudmoreExamMistakeHelper\CloudmoreEMH-v1.0.2-win-x64\
```

请直接使用桌面或开始菜单中的“云墨研题”图标启动。该快捷方式通过 Windows 自带的受信任启动器在后台启动 exe，控制台最小化，不会触发 SmartScreen，也不需要打开任何脚本。

不要直接双击 `CloudmoreEMH.exe`：Windows 对新的、尚未被 Microsoft 收录的 exe 仍会按应用信誉弹 SmartScreen，即使 exe 已由 SangMoL 自签名。这是 SmartScreen 的机制，不是程序内改一个开发者名称就能绕过的。CloudmoreRoute 不弹是因为它已经在你的电脑上积累过本地运行记录/允许记录。

exe 已使用 **SangMoL** 自签名代码证书签名，文件属性 → 数字签名中可以看到发布者。证书同时安装在本机当前用户的“受信任的根证书颁发机构”和“受信任的发布者”中。

必须说明：SmartScreen 是否对**联网下载的文件**弹出提示，由文件来源标记和 Microsoft 在线信誉决定，不能靠程序内的开发者名称修改。自签名证书只能验证发布者和完整性，不能让新文件立即获得 Microsoft 信誉；要彻底取消所有联网下载提示，只能购买公共代码签名证书（推荐 EV）或上架 Microsoft Store。因此成品改为固定文件夹交付，不再使用 zip。

如果复制到另一台电脑，先运行 `安装SangMoL证书.cmd`，再运行 `启动云墨研题.cmd`。

## 功能

- **主页**：实时时钟、每次进入随机刷新的 1,210 句励志语、多倒数日、费曼复习到期提醒。
- **导入题目**：科目 → 阶段 → 教材版本 → 内置单元目录的联动选择，支持最近选择、考点、题型、图片、解析和定期复习计划。
- **题目库**：卡片式题目列表，按科目、阶段、教材版本、题型和关键词筛选，支持收藏、查看详情、复习和加入组卷。
- **复习**：填空题逐字比对，正确字标绿、错误字标红并显示正确度；选择题自动打乱选项；判断题判断正误；完成后可进行 1–5 星自我评分。
- **快速组卷**：从题库选题、随机排序、上移 / 下移、保存到历史，并生成 Word 试卷；大题自动预留书写空间，支持插入题目照片。
- **历史组卷**：保存的试卷可以再次下载 Word、打开最近文件、查看题目清单。
- **小工具**：可配置时长的番茄钟。
- **设置**：默认教材版本 / 年级（按学期自动推进）、RGB 主题色、倒数日颜色、数据目录、介绍、版权与更新日志。
- **首次引导**：首次启动时显示浮空初始化面板，可选择默认教材版本与年级，完成后显示欢迎页。

## 内置数据

- `Assets/Data/quotes.json`：1,210 句励志语。
- `Assets/Data/curriculum.json`：9 个科目 × 24 个学期 × 多教材版本的内置单元目录。
- `Assets/试卷模板.docx`：Word 试卷版式参考（A4、标题居中加粗、班级 / 姓名 / 座号栏）。

## 构建

要求：

- Windows 10 1809+（推荐 Windows 11）
- .NET SDK 8.0
- Visual Studio 2022（含 Windows App SDK / WinUI 3 工具）或 `dotnet` CLI

```powershell
dotnet build .\CloudmoreEMH.csproj -c Release -p:Platform=x64
```

运行：

```powershell
.\bin\x64\Release\net8.0-windows10.0.26100.0\win-x64\CloudmoreEMH.exe
```

发布自包含目录：

```powershell
dotnet publish .\CloudmoreEMH.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o .\publish
powershell -ExecutionPolicy Bypass -File .\sign-release.ps1 -Target .\publish
```

把 `publish` 复制为固定成品文件夹 `CloudmoreEMH-v1.0.2-win-x64`，不要通过 zip 分发。签名脚本会使用本机的 SangMoL 代码签名证书，并把公开证书复制到 `Assets\Certificate`。

## 测试

```powershell
dotnet run --project .\CoreTests\CoreTests.csproj -c Debug
```

测试覆盖励志语数量、教材目录、阶段自动推进、答案相似度以及 Word 导出的结构 / 图片 / 大题留白。

## 数据位置

默认保存在：

```text
%LOCALAPPDATA%\CloudmoreEMH
```

包含 `questions.json`、`papers.json`、`countdowns.json`、`settings.json`、`Images\`、`Papers\`。设置页可直接打开数据目录。

可通过环境变量 `CLOUDMORE_EMH_HOME` 指向其他目录，便于测试或便携使用。

## 版本

从 v1.0.0 开始，每次需求构建递增补丁版本。发布前可运行：

```powershell
.\bump-version.ps1 -Part patch
```

脚本会同步更新 `CloudmoreEMH.csproj` 中的 `Version`、`AssemblyVersion`、`FileVersion` 与 `build-version.txt`。更新日志请在 `Services/AppInfo.cs` 的 `UpdateLogs` 中补充。

## 目录

```text
Assets/          图标、内置数据、试卷模板
Controls/        RGB 颜色编辑器
Converters/      XAML 值转换器
Models/          题目、试卷、设置等数据模型
Pages/           主页、导入、题库、详情、复习、组卷、历史、工具、设置
Services/        本地存储、阶段推进、教材目录、相似度、Word 导出、主题
CoreTests/       纯逻辑与 DOCX 结构测试
tools/           内置数据生成脚本
```

© 2026 SangMoL · Cloudmore Studio。保留所有权利。
