# 订票助手 2026（TobaNext）

**12306 非官方桌面客户端** —— 基于原版「订票助手.NET」（作者：木鱼 / [iccfish](https://github.com/iccfish/Cn12306UnofficalClient)）的思路与开源协议，
针对 2026 年 12306 现行接口重写网络层，并用全新的自绘界面替代了已过时的 WinForms + DotNetBar 界面。

- 平台：Windows 10 / 11（.NET Framework 4.8）
- 项目目录：[`src/TobaNext`](src/TobaNext/README.md)
- 更新说明（改了什么 · 界面说明）：[`src/TobaNext/CHANGES.md`](src/TobaNext/CHANGES.md)
- 项目文档：[`src/TobaNext/README.md`](src/TobaNext/README.md)

## 功能

- **车票查询**：车站搜索（中文 / 拼音 / 首字母 / 电报码）、15 天预售日历、余票卡片列表（席别余票 + 票价 + 车次标签）、车次类型 / 时段 / 只看有票筛选、出发 / 历时 / 价格排序、自动刷新
- **扫码登录**：12306 App 扫码，登录态保存在本机并在下次启动时自动校验恢复
- **常用联系人**：读取 12306 账号下的联系人，下单时多选（每单最多 5 人）
- **提交订单**：`submitOrderRequest → initDc → checkOrderInfo → getQueueCountAsync → confirmSingleForQueueAsys → queryOrderWaitTime`，成功后复制订单号并引导去官网支付
- **外观**：浅色 / 深色主题、无边框圆角窗口、高分屏 DPI 适配

## 构建

需要 Visual Studio 2022 生成工具（或完整 VS）与 NuGet：

```powershell
msbuild src\订票助手.sln /t:Restore
msbuild src\订票助手.sln /p:Configuration=Release
```

输出：`src\TobaNext\bin\Release\订票助手2026.exe`（与同目录的 `Newtonsoft.Json.dll` 一起分发即可运行）。

## 已知限制

- 真实下单若遇到 12306 滑块 / 图形验证码会停止并提示，请改用官网或官方 App 完成；
- 候补下单、改签退票、学生票 / 儿童票下单未实现；
- 支付跳转 12306 官网完成。

## 许可与致谢

- 原版「订票助手.NET」由 木鱼（[iccfish](https://github.com/iccfish/Cn12306UnofficalClient)）自 2013 年起开发并开源（GNU GPL-3.0）。
- 本项目同样以 **GNU GPL-3.0** 发布，仅用于学习交流，与 12306 官方无关，请遵守 12306 使用规则，严禁用于倒票等违规行为。
