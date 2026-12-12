# 本地密码库 v1.3.3 更新说明

发布日期：2026-12-12

- 版本：1.3.3（FileVersion 1.3.3.0）
- 平台：Windows x64
- 产物：`LocalPasswordVault.exe`（.NET 10 自包含压缩单文件，无需安装运行时）
- 性质：独立代码审查与针对性实测后的缺陷修复；不改变数据库结构、配置结构与备份文件格式

## 一、修复的缺陷

1. **高：损坏的密文列导致未处理异常**
   - 现象：`Entries` 表中 `UsernameCipher` / `PasswordCipher` / `ExtraCipher` 若为 NULL、文本或空 BLOB，`Get` 中的 `(byte[])reader.GetValue(...)` 抛 `InvalidCastException`，界面层没有对应捕获，程序进入通用异常处理。
   - 修复：新增 `ReadCipher` 统一校验列类型与非空，异常一律转为友好提示“无法读取该条目，数据库文件可能已损坏。”
   - 验证：把密文列改成文本的实测用例，修复前抛 `InvalidCastException`，修复后抛 `StorageException`。

2. **高：备份载荷缺少来源与版本校验**
   - 现象：`ReadBackup` 只检查 `App` 非空、只限制 `SchemaVersion` 上界，来自其他程序的备份、`-5` / `0` 等非法结构版本都被当成“旧版兼容导入”接受。
   - 修复：校验 `App == "LocalPasswordVault"`、`SchemaVersion >= 1`、条目列表中不含 `null` 元素；不匹配时给出明确的格式错误提示。
   - 验证：构造 `App=SomeOtherApp, SchemaVersion=-5` 与 `SchemaVersion=0` 的加密文件，修复前均被接受，修复后均被拒绝。

3. **高：含 `null` 条目的备份在导入时崩溃**
   - 现象：`ReplaceDatabase` 直接访问 `entry.Name`，载荷中 `Entries = [null]` 时抛 `NullReferenceException`，且不属于 `BackupException`，设置窗口的异常处理链无法给出正确提示。
   - 修复：`ReadBackup` 提前拒绝；`ReplaceDatabase` 再做一次防御性检查并抛出 `BackupException`，明确说明“原数据库未修改”。
   - 验证：修复前抛 `NullReferenceException`，修复后返回友好错误且原数据库保持不变。

4. **中：覆盖失败时误报“自动恢复失败”**
   - 现象：目标数据库为只读时覆盖失败，但目标文件其实从未被修改，提示却写成“且自动恢复失败”，制造数据已损坏的错觉。
   - 修复：失败时先用 SHA256 比对目标文件与导入前 `.bak`，一致则明确报告“原数据库未被修改”；不一致才尝试回滚，并把回滚也改成同目录临时文件 + 原子替换，避免恢复中途失败写出半份数据。
   - 验证：只读目标用例，修复前提示“且自动恢复失败”，修复后提示“原数据库未被修改”，且原条目完整。

5. **中：导出备份会先截断已有文件**
   - 现象：覆盖导出已有 `.vault` 时直接 `File.WriteAllBytes`，写入中途失败（磁盘满、权限变化）会破坏上一份可用备份。
   - 修复：先写同目录临时文件，再 `File.Replace` / `File.Move` 原子替换，失败时清理临时文件，原备份保持不变。

6. **中：界面异常后仍停留在已解密状态**
   - 现象：`DispatcherUnhandledException` 只是把异常标记为已处理并弹提示框，已解密的条目内容仍留在界面上。
   - 修复：异常兜底处理提前到单实例检查之前注册；发生异常时先清空敏感内容、切回解锁页（不自动弹 Windows Hello），再提示用户；单实例检查本身失败时按“失败关闭”退出，不加载任何密码数据。

7. **中：DPAPI 明文副本未擦除**
   - 修复：`Protect` 擦除 UTF8 编码后的明文 `byte[]`；`Unprotect` 擦除解密得到的 `byte[]`；备份解密认证失败时擦除明文缓冲区。托管字符串仍无法可靠擦除，见“已知限制”。

8. **低：单实例保护健壮性**
   - `Global\` 互斥体因同名对象 DACL 不可访问时回落到 `Local\` 会话命名空间，避免启动时崩溃；
   - `Dispose` 关闭监听中的命名管道，让阻塞在 `WaitForConnection` 的后台线程退出；
   - 修正注释：激活回调在监听线程执行，由 `MainWindow.ActivateFromExternalInstance` 负责切回 UI 线程。

## 二、改进

- **新建 / 编辑条目的密码默认遮挡**：密码输入改为 `PasswordBox`，旁边增加“显示 / 隐藏”切换；可见态与遮挡态内容同步，保存、取消与闲置锁定时两种输入都被清空。此前编辑页用普通 `TextBox` 直接显示密码明文。
- 日志措辞修正：非闲置原因回到锁定页时不再写“闲置锁定：…”，改为通用描述。

## 三、验证范围

- Release 构建：0 错误、0 警告（本地 .NET SDK 10.0.403）。
- 隔离验证工程（不改动仓库、只在临时目录操作）共 27 项断言全部通过，覆盖：
  - 加密备份往返（0 / 1 / 16 / 1024 / 100000 字节）、错误密码、篡改 KDF 头部、篡改 GCM tag、7 种截断长度；
  - 载荷来源 / 版本 / null 条目校验；
  - 正常导出 → 导入 → `.bak` 生成 → 条目与设置保留；
  - 损坏密文列、只读目标覆盖失败与回滚提示。
- 未改动：DPAPI(CurrentUser) 存储模型、PBKDF2(210,000 次 / SHA256) + AES-256-GCM 备份格式、Windows Hello 验证流程、闲置锁定与删除保护语义、备份文件格式版本与配置版本。

## 四、已知限制

- 单实例保护只防止同一用户会话重复打开密码库，不能防御内存读取、进程注入、录屏或管理员级工具。
- .NET 托管字符串无法可靠擦除；程序对派生密钥、JSON 载荷、DPAPI 加解密的明文 `byte[]`、认证失败的解密缓冲区调用 `CryptographicOperations.ZeroMemory`，但无法保证托管字符串立即从内存消失。
- 本机 `passwords.db` 由 DPAPI（CurrentUser）保护，同一 Windows 账户才能直接解密；跨用户 / 跨电脑需使用 `.vault` 备份。
- 导入会替换整个密码库，覆盖前自动在同目录生成 `passwords.db.<时间戳>.bak`；历史 `.bak` 不会自动清理。
- 真实 Windows Hello 交互、修改 PIN 后再次验证、跨电脑导入、未安装 .NET 的机器上运行等，仍需人工验收。
- Windows Hello 必须已在系统中配置 PIN / 指纹 / 人脸，否则无法解锁。

## 五、校验

- 文件：`LocalPasswordVault.exe`
- 字节数：69,634,262
- 版本：1.3.3.0
- SHA256：`794FD0DEAD888F3682EA3BCAD13704F6EE2E2072C366F0C4C67114910AFADB93`
