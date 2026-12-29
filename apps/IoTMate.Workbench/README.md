# IoTMate 在线工作台

[工作台](https://iotmate.net/workbench) 负责身份验证、账户设置、文字对话和图片生成。SonnetDB 继续保存已有服务端数据。原 iotmate.net 登录会话无法跨域，用户需要重新登录。

公开页面和下载由 IoTMate Portal 提供。桌面端使用 IoTMate Client。浏览器工作台通过 `/api/sonnet/*` 与 `/api/iotmate/*` 访问原服务，网页模型列表使用 `/api/online/models`。对外密钥接口是 `https://iotmate.net/v1`。

## 本地运行

运行 `pnpm install --frozen-lockfile`、`pnpm test` 和 `pnpm run dev`。设置 `IOTMATE_DEV_API_ORIGIN` 指定开发 API，默认使用本机 8090。独立运行时需同时提供门户 Logo 及首页路由。

## 生产发布

参见[仓库发布说明](../../README.md)。设置发布标识后运行 `pnpm run build`，仅分发发布清单内的资源。容器中的原工作台入口仍用于转发到既有 API。工作台基线提交与正式桌面安装包各自记录。

## 帮助、关于与版本信息

“设置 → 帮助”提供使用手册，包含对话、图片和姿势、分类分页、项目与会话、账户接入、快捷键和常见问题。“设置 → 关于”显示程序介绍和当前工作台构建信息；“我的 IoTMate”菜单也有独立入口。

工作台版本读取本目录 `package.json`。构建时可提供 `IOTMATE_BUILD_COMMIT`（完整 Git SHA）、`IOTMATE_RELEASE`（发布标识）和 `IOTMATE_BUILD_TIME`（ISO 时间）。Docker 构建使用同名 `--build-arg`。指定发布标识时必须提供有效提交号；本地构建没有 Git 信息时显示“未提供”，不伪造版本。旧的 `IOTMATE_*` 环境变量仍作为迁移期间的兼容回退。

版本信息同时写入页面常量和 `dist/build-info.json`，可通过 `/build-info.json` 独立核对线上发布。关于页显示的是工作台界面版本，不代表 API 服务或 Windows 安装包版本。
