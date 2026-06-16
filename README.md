# n2n Windows Client (.NET 3.5)

这是一个专为 Windows 平台设计的 n2n (P2P VPN) 客户端图形界面程序。基于 .NET Framework 3.5 构建，具有良好的向后兼容性，适用于包括老旧 Windows 系统在内的各种 Windows 环境。

> [!IMPORTANT]
> **运行权限要求**：本项目涉及虚拟网卡（TAP）的配置和 edge.exe 进程的启动与生命周期管理，因此在运行时**必须以管理员身份运行**（程序已通过 `app.manifest` 默认配置请求管理员权限）。

---

## 目录

- [主要特性](#主要特性)
- [项目结构](#项目结构)
- [开发要求](#开发要求)
- [编译与构建](#编译与构建)
- [快速开始](#快速开始)

---

## 主要特性

- **.NET 3.5 兼容**：可以在未安装高级 .NET Framework 版本的旧机器（如 Windows 7/XP）上运行。
- **MVVM 架构设计**：采用 WPF (Windows Presentation Foundation) 配合 MVVM 设计模式，确保界面与业务逻辑的良好解耦。
- **多配置文件管理**：支持保存多个 n2n 节点配置，方便一键切换。
- **底层网络诊断**：提供网卡接口诊断、链路连通性测试以及 edge 进程状态管理。
- **多版本引擎支持**：支持自动识别并加载不同版本的 n2n edge 引擎（如 v2 和 v2.6）。

---

## 项目结构

本解决方案包含以下三个核心组件项目：

- **WindowsClient.App**：用户界面（WPF 应用），负责与用户的直接交互和状态呈现。
- **WindowsClient.Core**：核心业务逻辑层，定义了所有的服务接口、实体模型（Models）及核心业务组件。
- **WindowsClient.Infrastructure**：底层技术基础设施层，实现网络服务、文件存储、进程管理以及系统日志等功能。

此外，项目根目录还包括：
- **WindowsClient.sln**：Visual Studio 整体解决方案文件。
- **build.bat**：一键编译脚本。
- **lib**：外部引用的类库（如 `WPFToolkit.dll`）。

---

## 开发要求

要编译或运行本项目，您需要以下环境：

1. **操作系统**：Windows XP SP3 或更高版本。
2. **.NET Framework**：.NET Framework 3.5 SP1。
3. **IDE**：Visual Studio 2008 / 2010 或更高版本（或任何支持 MSBuild 3.5 构建的开发环境）。
4. **TAP 驱动**：目标机器上需要安装 TAP-Windows 驱动（用于创建虚拟网卡）。

---

## 编译与构建

项目提供了一键编译脚本 build.bat：

1. 以管理员权限打开命令提示符（CMD）。
2. 在项目根目录下执行编译脚本：
   ```cmd
   build.bat
   ```
3. 脚本将自动调用 MSBuild 对解决方案进行 Release 配置编译，并将生成的单文件客户端复制到根目录下的 `build-output\n2n-client-v35.exe` 中。

---

## 快速开始

1. **安装网卡驱动**：请先在系统中安装 TAP-Windows 驱动。
2. **放置 n2n 引擎二进制文件**：
   本项目为客户端壳程序，不直接打包 `edge` 二进制文件。程序会自动扫描运行目录下的 `bin` 文件夹：
   - 将 [v2 版本](https://github.com/lucktu/cnn2n)的 `edge.exe` 重命名为 `edge-v2.exe` 并放置于 `bin\` 目录下。
   - 将 [v2.6 版本](https://github.com/sinnerliu/n2n6)的 `edge.exe` 重命名为 `edge-v26.exe` 并放置于 `bin\` 目录下。
3. **运行程序**：双击运行生成的客户端程序（程序会自动请求管理员权限）。
4. **配置节点**：在界面中输入超级节点（Supernode）的 IP 和端口、社区名称（Community）、密钥等，选择对应的 edge 版本，即可一键启动连接。
