# 订票助手 2026（TobaNext）

在原版「订票助手.NET」（WinForms + DotNetBar，界面停留在 Office 2007 风格）的基础上重新实现的现代化客户端：
**全新的自绘界面** + **面向 2026 年 12306 现行接口重写的网络层**。

- 目标框架：.NET Framework 4.8（Windows 10 / 11）
- 界面技术：WinForms 自绘控件（无第三方 UI 库依赖），支持高分屏（DPI 感知，按 96 DPI 逻辑像素布局后统一缩放）
- 网络层：`HttpClient` + `CookieContainer`，全程 HTTPS / TLS 1.2
- 仅依赖 NuGet 包 `Newtonsoft.Json`

## 功能

| 模块 | 说明 |
| --- | --- |
| 车票查询 | 车站搜索（中文 / 全拼 / 首字母 / 电报码）、预售期 15 天日历、余票列表、席别余票与票价、车次筛选（车次类型 / 出发时段 / 只看有票）、排序（出发 / 历时 / 价格）、自动刷新 |
| 扫码登录 | 12306 App 扫码登录（create-qr64 → checkqr → uamtk → uamauthclient），登录态加密保存于本机并在下次启动时校验恢复 |
| 常用联系人 | 读取 12306 账号下常用联系人，支持下单时多选（每单最多 5 人） |
| 提交订单 | 选择乘客与席别后走完整下单流程：提交订单请求 → 校验订单信息 → 查询排队 → 锁定席位 → 轮询排队结果，成功后复制订单号并跳转官网支付 |
| 设置 | 刷新间隔、默认自动刷新 / 学生票、深色模式、窗口置顶、查询接口信息、本地数据目录、退出登录 |
| 外观 | 浅色 / 深色两套主题，无边框圆角窗口、自绘标题栏与侧边导航 |

## 2026 年接口适配说明（与原版 2023 年代码的差异）

1. **余票查询路径动态化**
   - 先 GET `/otn/leftTicket/init` 解析页面中的 `CLeftTicketUrl`（当前为 `leftTicket/queryG`，历史上出现过 `queryZ/queryA/queryG/queryI` 等轮换）。
   - 若响应 `status=false` 且带有 `c_url`，自动切换路径重试一次；路径失效时重新读取 init 页面。
   - 参数沿用 `leftTicketDTO.train_date / from_station / to_station / purpose_codes`，学生票查询使用 `purpose_codes=0X00`。

2. **解析 2026 新版余票数据 `yp_info_new`（字段 39）**
   - 每条车次数据仍为 `|` 分隔的 59 个字段，但原版使用的 `yp_info`（字段 12）已变为密文。
   - 新字段 `yp_info_new` 每 10 位一组：`席别代码(1) + 票价×10(5) + 余票(4)`；余票 ≥ 3000 表示“无座/有”（实际张数 = 余票 − 3000）。
   - 同时解析出**票价**与**余票数**（原版需另调接口查价）。
   - 席别代码覆盖官方现行字典：`9` 商务座、`P` 特等座、`M` 一等座、`D` 优选一等座、`O` 二等座、`S` 二等包座、`6` 高级软卧、`A` 高级动卧、`4` 软卧、`I` 一等卧、`J` 二等卧、`3` 硬卧、`F` 动卧、`2` 软座、`1` 硬座/无座、`H` 其他。
   - 解析 `dw_flag`（字段 46）展示“智能动车组 / 复兴号 / 静音车厢”标签，`houbu_train_flag`（字段 37）识别可候补车次。
   - 无法解析 `yp_info_new` 时回退到经典字段（`swz_num / tz_num / zy_num / ze_num / …`）。

3. **扫码登录流程**
   - `POST /passport/web/create-qr64`（appid=otn）获取 `uuid` 与 base64 二维码图片。
   - `POST /passport/web/checkqr` 轮询，返回码为字符串：`0` 未扫码、`1` 已扫码待确认、`2` 确认登录、`3` 已失效、`5` 系统异常。
   - `POST /passport/web/auth/uamtk` 取 `newapptk`（兼容 JSONP 包装的响应），再 `POST /otn/uamauthclient` 完成登录。
   - 启动时通过 `POST /otn/index/initMy12306Api` 校验本地会话是否仍有效。

4. **常用联系人**
   - 改用 `POST /otn/confirmPassenger/getPassengerDTOs`（原版为抓取 `modifyUser/initQueryUserInfo` HTML 页面），并解析 `allEncStr` 用于下单。

5. **下单链路（按 2026 年官方页面调用顺序）**
   ```
   POST /otn/leftTicket/submitOrderRequest
   POST /otn/confirmPassenger/initDc            （解析 globalRepeatSubmitToken 与 ticketInfoForPassengerForm）
   POST /otn/confirmPassenger/checkOrderInfo
   POST /otn/confirmPassenger/getQueueCountAsync
   POST /otn/confirmPassenger/confirmSingleForQueueAsys（同步车次为 confirmSingleForQueue）
   GET  /otn/confirmPassenger/queryOrderWaitTime（轮询；超时后回退查询 queryOrder/queryMyOrderNoComplete）
   ```
   - `submitOrderRequest` 的 `status` 为布尔值（兼容 `"true"` / `1` 等序列化形式），消息从 `messages` / `data.errMsg` 等字段聚合。
   - 订单提交凭证使用 `REPEAT_SUBMIT_TOKEN`；多乘客的 `passengerTicketStr` / `oldPassengerStr` 以 `_` 拼接。

6. **界面层**
   - 原版 5.4 万行 WinForms + DevComponents DotNetBar 界面不再维护，改为全新的自绘界面：
     `MainForm`（侧边导航 + 顶栏 + 状态栏）、`QueryPage`、`OrderPage`、`PassengersPage`、`SettingsPage`、`AboutPage`、
     `TicketListView`（虚拟滚动自绘列表）、`StationPopup`、`CalendarPopup`、`LoginDialog` 等。

## 已知限制（2026 年 12306 风控）

- **滑块 / 图形验证码**：当 `initDc` 返回 `if_check_slide_passcode=1` 或 `checkOrderInfo` 返回 `ifShowPassCode=Y` 时，12306 要求人机验证，本客户端会明确提示并终止下单，请改用官网或官方 App 完成。
- **支付**：下单成功后会复制订单号并打开 12306 支付页面，支付需在浏览器中登录后完成。
- **候补下单、改签、退票、学生票/儿童票下单** 尚未实现（学生票开关仅影响查询的 `purpose_codes`）。
- 12306 对 TLS 指纹、`RAIL_DEVICEID` 等设备指纹和请求频率有风控策略；本客户端以正常的网页接口节奏请求，若遇到“系统忙 / 登录已失效 / 风控”等提示，请降低刷新频率或稍后再试。请合理使用，严禁用于倒票等违规行为。

## 构建

需要 Visual Studio 2022 生成工具（或完整 VS）与 NuGet：

```powershell
# 还原（ReferenceAssemblies + Newtonsoft.Json）
msbuild src\订票助手.sln /t:Restore
# 构建全部项目（旧版 TOBA + 新版 TobaNext）
msbuild src\订票助手.sln /p:Configuration=Release
```

新版可执行文件输出：`src\TobaNext\bin\Release\订票助手2026.exe`（单 exe + Newtonsoft.Json.dll 即可运行）。

> 说明：旧版 `TOBA` 项目依赖 `bin\` 目录下的 `DevComponents.DotNetBar2.dll`、`BetterListView.dll`（版权归各自厂商），
> 已改为相对路径 `..\..\..\bin\` 引用；三个旧项目的 .NET Framework 4.0/4.5 引用程序集通过
> `Microsoft.NETFramework.ReferenceAssemblies` 包提供，因此无需额外安装旧版 targeting pack。

## 本地数据

`%LOCALAPPDATA%\TobaNext\`

| 文件 | 内容 |
| --- | --- |
| `settings.json` | 配置（刷新间隔、主题、窗口置顶等） |
| `cookies.json` / `session.json` | 登录会话（仅保存在本机，设置页可退出登录清除） |
| `stations.js` | 车站数据缓存（来自 12306 `station_name.js`，14 天有效） |
| `logs\app.log` | 运行日志（超过 1MB 自动轮转） |

## 目录结构

```
src/TobaNext/
├─ Program.cs             入口（DPI、TLS、主题初始化）
├─ Core/
│  ├─ HttpSession.cs      HttpClient 会话、Cookie 持久化、JSON/JSONP 工具
│  ├─ StationService.cs   车站数据（station_name.js 解析、搜索、缓存）
│  ├─ TicketApi.cs        余票查询（动态查询路径、新版余票字段解析）
│  ├─ AuthApi.cs          扫码登录、用户信息、常用联系人、退出登录
│  ├─ OrderApi.cs         2026 下单链路
│  ├─ AppSession.cs       全局会话与登录状态
│  ├─ Models.cs / AppSettings.cs / AppPaths.cs / AppLog.cs
└─ UI/
   ├─ Ui.cs / Theme.cs    逻辑像素缩放与绘图工具、浅色/深色主题
   ├─ Controls/           自绘控件（按钮、开关、标签、列表、弹层等）
   ├─ Dialogs/LoginDialog.cs
   ├─ Pages/              查询 / 订单 / 联系人 / 设置 / 关于
   └─ MainForm.cs         无边框圆角主窗口
```

## 许可与致谢

- 原版「订票助手.NET」作者：木鱼（[iccfish](https://github.com/iccfish/Cn12306UnofficalClient)），GNU GPL-3.0。
- 本项目同样以 GPL-3.0 发布，仅用于学习交流，与 12306 官方无关。
