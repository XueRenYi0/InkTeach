# 规格：界面强自定义 P0——ActionRegistry / Surface 清单 / Profile·Layout Schema v0 / 迁移（2026-12-16）

> 状态：**P0 规格 v0（分析/设计阶段；不改产品代码）**。依据：`计划-界面强自定义总计划-2026-12-16.md`、`分析-界面强自定义-原则架构与参考调研-2026-12-16.md`。
> 决策原则：架构/安全边界（固定三层职责、原生高频层、同源预览、单实例、触控 ≥40、Profile 不隔离批注数据）写死；**其余不确定项全部设计成“默认模板/预设 + 用户可配置选项”，不写死**。

---

## 1. 固定 Surface（界面面）清单

| Surface ID | 职责 | 默认可见 | 可关闭/可空 | 备注 |
| --- | --- | --- | --- | --- |
| `mainBar` | 主栏：最高频快捷 | 是（必须保留保底入口） | 动作可少，但不能无保底 | 横条/竖条/网格等模板；可拖位置 |
| `secondaryBar` | 副栏（二级展开）：用户自定动作集，图标+文字网格 | 模板决定；**可整块关闭** | 可空/可关 | **不分组、不滚动、一次全显**；容量校验；不是“全部工具必须在此” |
| `more` | 更多面板：页面/工作流/系统目录 | 是（保持不变） | 入口保底（受保护） | v1 内容不搬到主/副栏；后续再议 |
| `pptPageBar` / `docPageBar` / `boardPageBar` | 底部/侧边页码条（按模式） | 按模式 | 位置/显隐可配 | 已有 PptBar；三区覆盖 |
| `docZoomBar` | PDF/图片缩放条（`[-][%][+]`） | 文档模式 | 可配位置 | 已有独立缩放条 |
| `edgePageBar` | 左右边缘翻页条 | 默认开（2026-12-16 起） | 可关 | 服务 PPT/白板，文档无 |
| `quickDisc` | 每 Profile 一个快捷圆盘（可折叠小圆钮） | 模板决定 | 可关/可折叠 | ≤8 项；区域可覆盖显隐/位置/专属槽位；≠ 现有呼出盘 |
| `selectionBar` / 属性卡片（BandCard） | 选中操作/当前工具属性 | 上下文 | — | v1 保持现有上下文位置，不放进二级展开；后续可纳入布局模型 |
| 手势说明/快捷键 | 帮助卡片/速查（设置+帮助+编辑侧栏） | — | — | 不是工具栏 Surface；内容按设备能力显示 |

> 三区关系：`base`（桌面/公共） + `overrides.{ppt,pdf,whiteboard}`；默认继承，高级可拆独立。`more` 目录不在 override 内（v1 固定）。

---

## 2. ActionRegistry 清单（稳定 ActionId v0）

命名约定：`<域>.<动作>`，全小写点分；身份永久冻结（类似现有 `CellKeys`），显示顺序/放在哪个 Surface 由 Profile 决定。`Kind`：
`Tool`（持续工具）/ `Toggle`（开关/面板）/ `Command`（一次性动作）/ `OpenPage`（打开页面/卡片）。
`Scopes`：`all` / `desktop` / `ppt` / `pdf` / `whiteboard`（由 Engine 能力查询最终裁决可用性）。

### 2.1 主栏/工具栏动作（对应当前 `Cell` 17 格 + 新展开）

| ActionId | 旧 `Cell`/key | 中文名（短标签） | Kind | 说明/Scopes |
| --- | --- | --- | --- | --- |
| `bar.ball` | `Ball`/`ball` | 收起 | Toggle | 展开/收成球；**受保护**（至少主栏或全局保留一条） |
| `bar.expand` | 新 | 展开/更多 | Toggle | 开合副栏（二级展开）；仅当 `secondaryBar.enabled` 时显示；受保护（副栏启用时不可删） |
| `tool.cursor` | `Cursor`/`cursor` | 箭头/鼠标 | Tool | 桌面/PPT=穿透，PDF=手掌，聚焦=拖动平移（行为随模式） |
| `board.toggle` | `Board`/`board` | 白板 | Toggle | 开/关白板 |
| `freeze.toggle` | `Freeze`/`freeze` | 定格 | Toggle | 冻结当前画面（`Ctrl+Q` 同路） |
| `tool.pen` | `Pen`/`pen` | 笔 | Tool | 再点开笔属性卡片 |
| `tool.highlighter` | `Highlighter`/`highlighter` | 荧光笔 | Tool | 再点开属性卡片 |
| `tool.laser` | `Laser`/`laser` | 激光笔 | Tool | 再点开属性卡片 |
| `tool.eraser` | `Eraser`/`eraser` | 橡皮 | Tool | 子类型看属性卡片 |
| `tool.text` | `Text`/`text` | 文本 | Tool | 点画布输入/编辑 |
| `tool.select` | `Select`/`select` | 选择 | Tool | 双击=全选；子模式看属性卡片 |
| `action.capture` | `Capture`/`capture` | 截屏 | Tool | 取景模式（再点属性卡片） |
| `panel.shapes` | `Shapes`/`shapes` | 图形 | Toggle | 开合图形面板 |
| `panel.library` | `Star`/`star` | 收藏 | Toggle | 开合收藏面板 |
| `action.undo` | `Undo`/`undo` | 后撤 | Command | 撤销 |
| `action.redo` | `Redo`/`redo` | 重做 | Command | 重做 |
| `panel.more` | `More`/`more` | 更多 | Toggle | 更多页面/系统目录；**受保护**（必须能在某启用 Surface 到达） |
| `page.clear` | `Trash`/`trash` | 清屏 | Command | 清空当前页（可撤销） |

> 旧 `Cell.Cursor` 在 PDF/聚焦下的语义映射不变；`ActionRegistry` 只负责触发，语义由 Engine 按当前模式解释。
> 现有 17 个旧格均能迁移；`bar.expand` 为新增动作；动作不进 `More` 页面目录（v1）。

### 2.2 更多面板条目（v1 内容不动；作为 OpenPage/Command 登记，供后续可选“固定到主栏”）

| 分组 | ActionId | 短标签 | Kind | 对应现有内容 |
| --- | --- | --- | --- | --- |
| 课堂 | `class.timer` | 计时器 | OpenPage | 计时器卡片（倒计时/正计时/秒表/时间） |
| 课堂 | `class.rollcall` | 点名 | OpenPage | 点名卡片 |
| 课堂 | `class.randomOne` | 随机一人 | Command | 随机抽一人（1.5s 自动关） |
| 墨迹/文件 | `file.save` | 保存 | Command | .inkb / 图片 |
| 墨迹/文件 | `file.open` | 打开 | Command | 板书/图片/PDF/PPT |
| 墨迹/文件 | `ink.replay` | 回放 | Command | 当前页墨迹回放 |
| 墨迹/文件 | `doc.close` | 关闭文档 | Command | 关闭 PDF/图片 |
| 墨迹/文件 | `doc.recent` | 最近文档 | OpenPage | 最近文档页 |
| 扩展 | `ai.question` | AI 出题 | OpenPage | AI 题卡（当前开关见 `AiEntryEnabled`） |
| 扩展 | `doccam.open` | 视频展台 | OpenPage | 展台会话 |
| 帮助 | `help.open` | 使用说明 | OpenPage | 说明页（含手势/快捷键） |
| 系统 | `plugins.page` | 组件 | OpenPage | 组件只读页 |
| 系统 | `settings.open` | 设置 | OpenPage | 设置页（分类/预览入口） |
| 系统 | `log.open` | 日志 | OpenPage | 日志页 |
| 系统 | `update.check` | 检查更新 | Command | 检查/应用更新 |
| 系统 | `app.restart` | 重启软件 | Command | 重启（先暂存） |
| 系统 | `app.exit` | 退出 | Command | 退出（落盘） |

> v1 约定：以上条目保持“更多”内，不进副栏默认；未来若允许“固定单个单步动作到主栏”，需先解决与“更多”重复入口规则（AGENTS §1 例外/移除策略）。

### 2.3 模式专属/浮层动作（按 Surface 的 `items` 引用；三区 override 使用）

| 区/条 | ActionId | 说明 |
| --- | --- | --- |
| 通用翻页条 | `page.prev` / `page.next` / `page.panel` / `page.menu` | 上一页/下一页/页号面板/菜单；按模式解释（PPT 命令走 WPS/Office，PDF/白板走内部） |
| 边缘翻页条 | `edge.prev` / `edge.next`（+ 中格页码只读） | 屏幕左右边缘三格；PPT/白板可用，文档无 |
| PPT 专属 | `ppt.focus` | 聚焦放大（放大镜格） |
| PPT 专属 | `ppt.exitShow` | 结束放映（尾按钮/菜单同一命令） |
| PPT 菜单 | `ppt.menu.autoSave` / `ppt.menu.replay` / `ppt.menu.clearAll` / `ppt.menu.exit` | 现有菜单四项（v1 保持 UI 菜单结构，仅登记 ID 供未来布局） |
| PDF 文档专属 | `doc.zoomOut` / `doc.zoomPct` / `doc.zoomIn` | 右下独立缩放条 |
| PDF 菜单 | `doc.menu.export` / `doc.menu.close` / …（按现有文档菜单登记） | v1 保持 |
| 白板专属 | `board.menu.background` / `board.menu.replay` / `board.menu.clearAll` / `board.menu.exit` | v1 保持 |
| 快捷圆盘 | `disc.items[]` 引用通用 ActionId | Profile 内容；区域可覆盖显隐/位置/专属槽位；≤8 |
| 呼出盘 | 沿用现有 `Ctrl+Alt+Shift+Q` 8 扇面 | v1 不改；与常驻圆盘区分（后续可整合配置） |

> `selectionBar`/属性卡片/上带仍是上下文 UI，不进入本表的可配置 Surface items（后续可单列）。

### 2.4 手势/行为偏好（不是 Surface 动作，进 Profile.preferences）

| Preference Key（拟） | 说明 | 当前状态 |
| --- | --- | --- |
| `gestures.mode` | 手势档 / 单指档（对应现 `touch.mode`） | 有 |
| `gestures.singleFingerRoam` | 单指漫游 | 当前代码固定 false |
| `gestures.twoFingerTapSelect` / `twoFingerHold` | 两指轻点开轮盘 / 两指长按 | 当前默认 true，待接独立开关 |
| `gestures.threeFingerErase` | 三指橡皮 | 当前默认 true，待接独立开关 |
| `gestures.palmErase` | 手掌/手背大面积擦除 | 当前默认 true，待接独立开关 |
| `gestures.palmLevel` | 手掌判定档位 | 有（`touch.palmLevel`） |
| （其他现有 UI/行为偏好） | 见 §4 迁移与 Profile.preferences | 迁移/兼容 |

> 手势介绍/开关：设置内“手势卡片”（按设备触摸能力显示）+ 更多/帮助速查 + 编辑侧栏；关闭时原位写明替代操作。
> 未确定的手势默认清单作为默认模板/用户可选项，不写死。

---

## 3. Profile / Layout Schema v0（草案 JSON）

```json
{
  "schemaVersion": 1,
  "id": "math",
  "name": "数学老师",
  "icon": "preset:math",
  "baseTemplate": "default",
  "surfaces": {
    "mainBar": {
      "enabled": true,
      "template": "bar.horizontal",
      "placement": { "anchor": "bottomCenter", "offset": { "x": 0, "y": 0 }, "workArea": true },
      "items": [
        "bar.ball", "tool.cursor", "tool.pen", "tool.eraser", "action.undo", "panel.more", "bar.expand"
      ]
    },
    "secondaryBar": {
      "enabled": true,
      "template": "grid",
      "layout": { "columns": 5, "autoColumns": true, "tileStyle": "iconAboveText", "showLabels": true },
      "placement": { "attachTo": "mainBar", "side": "auto", "gap": 8, "follow": true },
      "items": [
        "tool.highlighter", "tool.laser", "tool.text", "tool.select", "action.capture",
        "panel.shapes", "panel.library", "action.redo", "page.clear", "board.toggle", "freeze.toggle"
      ]
    },
    "quickDisc": {
      "enabled": true,
      "collapsedDefault": true,
      "placement": { "anchor": "rightBottom", "offset": { "x": 16, "y": 96 } },
      "items": ["tool.pen", "tool.eraser", "action.undo", "page.next", "page.prev"]
    }
  },
  "overrides": {
    "ppt": {
      "surfaces": {
        "pptPageBar": { "template": "bar.horizontal", "placement": { "anchor": "bottomLeft", "offset": { "x": 16, "y": 16 }, "followMainBar": false }, "items": ["page.prev","page.panel","page.next","page.menu","ppt.focus"] }
      },
      "quickDisc": { "enabled": true, "extraItems": ["ppt.focus", "ppt.exitShow"] }
    },
    "pdf": {
      "surfaces": {
        "docPageBar": { "items": ["page.prev","page.panel","page.next","page.menu"] },
        "docZoomBar": { "placement": { "anchor": "bottomRight", "offset": { "x": 16, "y": 16 } }, "items": ["doc.zoomOut","doc.zoomPct","doc.zoomIn"] }
      },
      "quickDisc": { "extraItems": ["doc.zoomIn", "doc.zoomOut", "doc.zoomPct"] }
    },
    "whiteboard": {
      "surfaces": {
        "boardPageBar": { "items": ["page.prev","page.panel","page.next","page.menu"] }
      },
      "quickDisc": { "extraItems": ["board.toggle"] }
    }
  },
  "preferences": {
    "gestures.mode": "gestures",
    "gestures.threeFingerErase": true,
    "gestures.palmErase": true
  }
}
```

**字段说明（v0）**：
- `surfaces.*.items`：有序 `ActionId[]`；未列出的动作 = 未使用（可拖回）；同一 ActionId 允许出现在多个 Surface（同实现，编辑器提示重复但不强制禁止）。
- `secondaryBar.enabled=false` 时界面不显示 `bar.expand`（即使 items 含它）；`bar.expand` 是受保护项（启用副栏时需可达）。
- **Validator 规则（架构安全/容量）**：
  1. `bar.ball`、`panel.more` 至少在一个启用 Surface 可达（保底入口）；否则报错并拒绝保存（或给“仍要保存”警告？v0 定为阻止+可恢复默认）；
  2. 若 `secondaryBar.enabled` 且非空，校验当前屏幕/DPI/UI 缩放下的网格容量；一次全显装不下 → 草案拒绝/提示最多 N 个（运行时绝不自动滚动/缩小点击目标）；
  3. 所有点击目标 ≥ 40×40 epx；容器在屏幕/工作区内夹取；锚点跟随解析合法；
  4. 未知 `ActionId`：忽略并警告/保留原始 JSON 供修复，不崩溃；
  5. 若全部书写类工具都不在任何启用 Surface（含圆盘？）→ 警告“课堂无书写工具，仍要保存吗？”（允许用户确认后保存，高自由度）；
  6. 配置坏/旧版本 → 迁移器；失败回退上一份好配置/内置默认。
- `overrides`：三区只覆盖需要差异的表面/字段；默认继承 `base`；可一键“拆成独立布局”。
- `preferences`：键值对，具体 schema 在实现阶段按 Engine/UI 参数表落地；v0 先定义结构与迁移。
- `icon`：预设名或文件路径（快捷方式生成用）；显示名 `name` 任意中文。

---

## 4. 旧配置 → Profile v0 迁移映射

| 旧设置 | 新去处 | 规则 |
| --- | --- | --- |
| `ui.profile` (`null/full`, `mini`, `custom`) | 内置默认 Profile 的 `baseTemplate` / 迁移策略 | 老用户保持现有工具条外观（AGENTS §5）：按旧可见格迁为一个 `legacy` Profile；新装用户用新默认模板 |
| `ui.unpinned`（稳定 key 列表） | 迁移后 `mainBar.items` 不包含这些 key | 旧 key→ActionId 映射：`ball→bar.ball, cursor→tool.cursor, board→board.toggle, pen→tool.pen, highlighter→tool.highlighter, laser→tool.laser, eraser→tool.eraser, text→tool.text, select→tool.select, capture→action.capture, shapes→panel.shapes, star→panel.library, undo→action.undo, redo→action.redo, more→panel.more, trash→page.clear, freeze→freeze.toggle` |
| `ui.cellOrder` | 迁移后 `mainBar.items` 顺序 | 按旧稳定 key 顺序翻译；未知 key 忽略并警告 |
| `ui.cellsVersion` | 迁移完成标记 | 迁移只跑一次；旧字段保留一轮过渡/备份 |
| `ui.dark/hide/uiscale/windowOpacity/pageEdge/boardPattern/boardStep/boardOpacity/coordGrid/dwellShape/pressure/taper/predict2/eraserProtectShapes/touch.*` 等 | Profile `preferences`（或全局 UI prefs 兼容区） | v1 迁移到 `default`/`legacy` Profile；engine 行为设置仍由 Engine schema 读取；后续逐步把 UI 专属参数改由 Profile 管理；不做一次性硬切（过渡期兼容读旧 `ui` 键） |
| 现有 `--profile <id>` 启动参数 | 新增（需加入 `StartupArgs.IsSwitchNotMode` 白名单 + 解析） | 同一 Windows 账户多 Profile；不带参数 = 最近使用/默认 Profile（待细化） |
| 现有 `ui.pageEdge` 默认开 | Profile `preferences` 兼容 | 保持默认开；关闭写 `"0"` 规则不变 |

**旧用户迁移安全**：迁移前自动备份 `settings.json` 到 `.before-profile-v2`；迁移失败保持旧 UI 运行并提示；不丢旧设置、不静默重置。

---

## 5. 内置默认模板 v0（只是默认预设，用户可改/可复制）

| 模板 | `mainBar`（示意） | `secondaryBar` | 说明 |
| --- | --- | --- | --- |
| `default`（新装） | `bar.ball, tool.cursor, tool.pen, tool.eraser, action.undo, panel.more, bar.expand` | 启用；放其余工具（荧光/激光/文本/选择/截屏/图形/收藏/重做/清屏/白板/定格） | 常用露主栏，其余一次全显在副栏；用户可关/改 |
| `minimal` | `bar.ball, tool.cursor, tool.pen, tool.eraser, panel.more` | 关闭（不显示展开） | 对应旧极简档；需要时可自己启用 |
| `legacy`（老用户迁移） | 旧可见 17 格按旧顺序（不含新 `bar.expand`） | 关闭 | 满足 AGENTS §5 旧用户工具条像素不变；用户可自行迁移到新样式 |
| `math` / `chinese`（示例/待细定） | `default` 的变体 + 各自偏好（默认笔色/粗细/手势/圆盘内容等） | 同 `default` 或用户改 | 先由用户从 `default` 复制修改，不强造学科刻板差异 |

> 模板均为“默认模板”，不限制用户自由；设置编辑器可另存/复制/删除（内置模板不可删，可恢复）。

---

## 6. 默认模板与未定项的处理规则（记住用户原则）

- 所有非架构偏好（主栏默认清单、副栏默认列数/位置、展开按钮文案、开关点击后是否收起、圆盘默认位置/内容、手势默认清单、模板偏好、颜色/字号等）都做成：**内置默认值 + Profile/设置可改 + 可恢复默认**；
- 架构/安全边界（固定三层职责、原生高频层、预览同源、单实例、Profile 不隔离批注数据、触控 ≥40、容量校验、保底入口、原子写/失败提示）作为规格固定项；
- 本 v0 中标“待细化/示意”的字段在实现时以配置字段落地，不写死；规格评审后可继续调整默认值。

---

## 7. P0 自检/后续（本阶段无代码）

- 本次交付为规格文档（无产品代码改动）；下一步 P1 将做纯逻辑原型 + L1 单测（ActionRegistry/Profile/迁移/布局求解）与 Avalonia 12 隔离试点，按要求提供测试结果与截图。
- P0 规格评审重点：ActionId 清单是否齐全；Validator 保底/容量规则；迁移是否保留老用户界面；默认模板清单；Profile/Surface 字段是否够表达用户自由度。

---

## 8. P1 实现后增补（2026-12-16）

P1 纯逻辑原型已落地（`src/InkUi/Framework/UiActions.cs` / `UiProfiles.cs` / `UiLayoutSolver.cs` / `UiProfileValidation.cs`），相对本规格 v0 增加/收敛如下：

1. **Placement 偏移语义**：从锚定边**向内为正**（`bottomRight` + `offset=(16,96)` = 距右 16、距底 96），不再向外叠加后被夹回角落；该修正已用单测覆盖。
2. **主栏容量**：新增 Error `mainBar.overflow`；主栏所需宽度超过工作区可用宽度（扣 `Margin*2`）时拒绝应用，禁止缩小点击目标。
3. **副栏固定列数容量**：`AutoColumns=false` 时按 `Columns×行数` 实际容量校验；自动列数仍按工作区计算；两者都不允许一次全显装不下。
4. **表面重叠提示**：新增 Warning `surface.overlap`；在 1.3× 缩放（逻辑工作区 985×554）默认自动 6 列时，副栏会与展开圆盘/翻页条重叠，提示用户改 4 列或换位置；P2 可再在 Solver 中做自动避让，但 P1 先保持“提示 + 用户可改”。
5. **校验去重**：继承自基础且本模式无 override 的表面不重复报同一问题；同一表面的重复动作只提示一次。
6. **默认模板不变**：`default`/`minimal`/legacy 迁移仍按本规格 §5；1.3× 重叠是已知默认侧发现，P2/P3 需要在模板或 Solver 层给出更聪明的默认解。
7. P1 隔离试点与数据见 `记录归档/实现-界面强自定义-P1-2026-12-16.md` 与 `reports/ui-spike-2026-12-16-aot/`；试点预览仍是简化绘制体，P2/P3 需抽 Overlay 同源渲染器做黄金截图。
