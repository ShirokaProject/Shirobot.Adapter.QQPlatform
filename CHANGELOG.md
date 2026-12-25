# Changelog

## [0.5.2] - 2026-12-25

### Added

- 将群聊及单聊收到的 `ark_data` / `miniapp` 卡片映射为 `RawSegment` 并保留完整 JSON（#3）。

### Fixed

- 将官方接口返回的 `http://*.qlogo.cn` 头像 URL 统一升级为 HTTPS（#2）。

## [0.5.1] - 2026-12-15

### Added

- 映射入站合并转发消息。

## [0.5.0] - 2026-11-17

### Added

- 实现 QQ 官方群黑名单、机器人群内状态、群资料与成员字段、用户资料 API。
- 实现 QQ 官方[图文卡片](https://bot.q.qq.com/wiki/develop/api-v2/changelog.html#_20261028)：群聊、私聊图文卡片。
- 实现群聊与私聊富媒体、引用回复。
- 新增 RichDemo 能力测试面板。

### Changed

- 目标 .NET 11，许可证切换为 Apache-2.0。

### Removed

- EchoProbe 示例和 .NET 10 支持。
