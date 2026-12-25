# 订票助手.NET

**12306非官方客户端** 是由 [**木鱼**](https://blog.fishlee.net/) 开发的基于 .NET 4.5 的全功能、非官方客户端。  

> 🆕 **2026 全新界面版（TobaNext）**：针对 2026 年 12306 现行接口重写了网络层（动态查询路径、新版 `yp_info_new` 余票字段、扫码登录、下单链路），
> 并使用全自绘控件重做了现代化界面（浅色 / 深色主题、高分屏适配、侧边导航）。项目位于 [`src/TobaNext`](src/TobaNext/README.md)，
> 输出为 `订票助手2026.exe`，可独立运行，不依赖 DevComponents / BetterListView。详见 [src/TobaNext/README.md](src/TobaNext/README.md)。

客户端支持 .NET 4.5 以上Framework，目前仅支持Windows平台，支持 Windows 7/8/10、2008/2012/2016 以及更新的系统。

目前不支持也不打算支持MacOS平台以及手机平台。原因自然不用问，问就是没时间，而且至少目前不擅长手机APP开发和Mac平台开发。

> 关于订票助手的使用说明，请参阅 [使用手册](https://blog.iccfish.com/docs/%e8%ae%a2%e7%a5%a8%e5%8a%a9%e6%89%8b-net/)

## 开源版说明

❤️❤️ 订票助手.NET由木鱼于2013年开始开发，至今已有八个年头。不管怎么说，都是时候进入下一个阶段了。

所以木鱼现在选择将其开源出来，算是给过去八年不知道多少个日夜的辛劳给个总结。

💥💥 **注意！** 订票助手.NET 是一款经过超过八年活跃开发的软件，由于实际情况限制，从实现到更新都非常粗暴，不会有多好的设计模式。您在阅读本软件代码的时候如果对设计模式有疑惑，觉得不太正确，**不要怀疑，就是不正确**，订票助手.NET基本上**是对功能和时间妥协后的产物**，请务必留意。

与线上版本相比，目前的开源版取消所有的在线功能（如网站登录、注册版本、内部版和捐助版、短信发送、服务器邮件发送、数据统计等等），以及部分后端需要服务器算法支撑的功能。

## 基本情况

- **开发平台**：Visual Studio 2022
- **开发语言**：**C#**(主要)、JavaScript(少量)
- **平台版本**：.Net Framework 4.5
- **项目开始日期**：2013年7月
- **软件性质**：免费软件

## 联系木鱼

关于此项目的技术问题，请提ISSUE，或至[本鱼的论坛](https://forum.iccfish.com/)中交流。

您也可以通过 [鱼的博客](https://blog.iccfish.com/) 或 [鱼的微博](https://weibo.com/imcfish) 来联系我。

如果觉得订票助手.NET有用，愿意请木鱼吃点零食或喝杯饮料，也感谢  [捐助助手](https://blog.iccfish.com/about/donate/)。

同时，本鱼还有微信公众号， [捐助助手](https://blog.iccfish.com/about/donate/) 这个页面下面有二维码，也欢迎关注。

最后，[鱼的官网](https://www.fishlee.net/)在此，感谢[后花园所有QQ群](https://www.fishlee.net/about/)成员中这八年的一直相伴，愿我们彼此安好。

## 三方库依赖

编译软件依赖两个独立的三方库，需要自行安装，并解决版权问题。

- DevComponents DotNetBar
- BetterListView

其中 BetterListView使用免费的Express版即可（但如果使用Express版，那么项目中的引用需要修改）。
