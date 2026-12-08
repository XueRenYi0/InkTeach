# 文档地图：哪个目录放什么

> **给 AI 和新人看的唯一入口。** 找东西先看这张表，别整仓 grep。

## 一句话边界

| 目录 | 性质 | 会变吗 | 谁在读 |
| --- | --- | --- | --- |
| `docs/` | **活文档**：跟着代码一起更新，有自动校验 | 会，随代码改 | **AI 每次任务都读** |
| `调研/` | **历史档案**：调研/计划/评审，做完就冻结 | 不会，按日期归档 | 人工查历史 |
| `reports/` | **产出物**：自检输出、性能基线、截图 | 每次跑自检新增 | 人工比对 |
| 根目录 | `AGENTS.md`（规则）、`README.*`（11 语言）、`CONTRIBUTING.md`、`CLAUDE.md` | 偶尔 | AI + 访客 |

**关键区别**：`docs/` 里的东西**改代码时要同步改**；`调研/` 里的东西**改代码时不要动**（它是历史快照，改了就等于篡改记录）。

## docs/ 里有什么

### AI 每次任务必读的四个索引

| 文件 | 作用 | 生成方式 |
| --- | --- | --- |
| `tree-map.md` | 每个 .cs 的行数 + 文件头 `[职责]` | `tools/gen-tree-map.ps1` 自动 |
| `section-map.md` | ≥600 行文件的内部段落 + 行号 | `tools/gen-section-map.ps1` 自动 |
| `module-map.md` | 30 条「需求词 → 首读文件 → 下一跳」 | **人工维护** |
| `state-map.md` | 私有字段的跨文件引用矩阵（爆炸半径） | `tools/gen-state-map.ps1` 自动 |

前两个有 `check-*.ps1` 校验新鲜度，过期为 FAIL。

### 规则与规范

| 文件 | 内容 |
| --- | --- |
| `dev-standard.md` | 10 条硬规则 + 提交流程 |
| `dev-rules.md` | 补充细则 |
| `architecture.md` | ADR 决策记录（ADR-001 ~ ADR-008） |
| `feature-specs.md` | 收藏弹窗 / 图形带 / 图片美化 的定稿规格 |
| `test-playbook.md` | 自检怎么跑、怎么判读 |
| `新手开发手册.md` | 环境搭建 |
| `app-run.md` | 启动参数说明 |

### 专项文档（改到才读）

`plugin-update.md`（插件更新协议）、`ADR-008-plugin-update.md`、
`doccam-gestures-palm.md`（展台手势）、`网站部署-OSS.md`

### ⚠️ 官网源码也在这里（历史原因）

`docs/` 同时是 **GitHub Pages 的发布根**，所以下面这些**不能移动、不能改名**：

```
index.html  features.html  math.html  classroom.html  download.html  privacy.html
style.css  i18n.js  site-release.js  release.json  robots.txt  sitemap.xml
CNAME  _headers
img/  i18n/
```

它们由 `tools/deploy-site.ps1` 的白名单上传，移动任何一个都会导致线上 404。
**看到这些文件不要当作文档整理对象。**

## 调研/ 里有什么

| 子目录 | 内容 |
| --- | --- |
| `调研/*.md`（158 个） | 调研报告、实现计划、设计评审。文件名带日期的是冻结快照 |
| `调研/优化记录/` | 性能优化过程、基线、交接单 |
| `调研/公式语料/` | LaTeX 公式样本 |
| `调研/宣传视频/` | 抖音宣传片素材 |
| `调研/demo/` | 演示脚本 |

**命名规律**（找历史时按这个搜）：

- `调研-<主题>.md`（长期参考，如 `调研-SnowAir对比-底层与功能.md`）
- `计划-<功能>-<日期>.md`（做之前写的方案）
- `设计-<功能>-<日期>.md`（交互/视觉定稿）
- `结论-<主题>-<日期>.md`（调研做完的结论）
- `评审-<主题>-<日期>.md`（回头看）

## reports/ 里有什么

| 路径 | 内容 |
| --- | --- |
| `reports/perf/` | 性能基线（**发版必存**，见最高原则 0.3） |
| `reports/func-<date>/` | 全量自检的原始输出（`out-*.txt` / `summary.json`） |
| `reports/selfcheck-triage-*.md` | 自检失败项的性质分类（哪些是环境、哪些是真 bug） |
| `reports/<主题>/` | 专项调研产出（ai-image-test / beautify-research 等） |

## 三条实用规则

1. **改代码 → 只改 `docs/`**。动了 `调研/` 就是改了历史记录。
2. **找实现细节 → 用 `tree-map` + `section-map` 定位行号**，不要整文件读。
3. **找历史决策「为什么这么做」→ 搜 `调研/` 和 `docs/architecture.md` 的 ADR**。

## 为什么不合并 docs/ 和 调研/

考虑过，结论是**不合并**：

- `docs/` 的文件**每次改代码都可能要更新**，而且被 `check-*.ps1` 盯着新鲜度
- `调研/` 是**只增不改**的档案，158 个文件 14MB，合并进来会让每次索引扫描变慢
- 两边的读者不同：AI 高频读 `docs/`，人低频查 `调研/`
- 强行合并会破坏所有历史文档里的相对引用

**这个边界本身就是设计**：活的进 `docs/`，死的进 `调研/`。
