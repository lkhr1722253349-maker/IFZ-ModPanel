# IFZ Mod Hub

Windows 启动器。将 Release 中的完整 ZIP 解压到 `Infection Free Zone.exe` 所在目录，双击 `IFZModHub.exe`。

- **主页**通过 Steam 启动游戏。
- **MOD**列出 BepInEx 插件目录中的 DLL，含已停用的 DLL。关闭游戏后可逐项切换或卸载。建筑补丁的两项开关独立保存。
- **社区仓库**在 MOD 页内。可直接获取已审核目录，校验 ZIP 和 DLL 后安装，并保留已停用模组的状态。作者可从 [投稿入口](https://github.com/lkhr1722253349-maker/IFZ-Mod-Repository/issues/new?template=submit-mod.yml) 提交作品。
- **存档**读取本机 `AppData\LocalLow\JutsuGames\Infection Free Zone\Saves`，支持打开目录和二次点击删除。游戏关闭时移入回收站；游戏运行时需打开包含该存档的加载列表，面板会调用游戏原生删除。Steam 云是否同步删除以客户端结果为准。
- **设置**包含发布与社区仓库地址，以及二次点击卸载面板和已安装 MOD。卸载项移入系统回收站。
- **关闭地形高低起伏**默认停用。启用后，游戏生成地图时使用平地分支。建议先用新档验证，现有地图缓存和旧档未做地形迁移测试。
- 面板打开时检查本仓库最新 Release。数字版本更高时下载并校验 Release 的 SHA-256，退出面板后替换面板程序。完整 ZIP 用于首次安装和更新随包插件。更新保留 MOD 开关和存档。

本仓库仅包含自制源码和构建脚本。完整安装包的加载器依赖来自 [IFZMods 的 BepInEx 5.4.23.2 安装目录](https://github.com/JaySNL/IFZMods/tree/1a32e999138e6d5740a5ecfd0f6ece6629833d05/manual-install)。

在已安装 BepInEx 的 Windows 游戏目录下构建时，运行 `build.ps1 -GameDir <游戏目录>`，生成文件位于 `dist`。




