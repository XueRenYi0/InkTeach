
================================================================
### P0.1 Retired predictors and why (do not re-propose these)
FILE: 记录归档\已停用-预测算法收口.md   lines 1-71 of 71
================================================================
    1: # 已停用：预测算法收口（2026-10-15，v9.0.8）＋ v6 退役（2026-10-15 当天晚，线性预测接入）
    2: 
    3: > 用户真机终测后拍板：**只留「改进版 v6」一份**，其余预测算法**退役、不再进编译**。
    4: > 原则照旧：**只停用、不删除**——全部源码备份在
    5: > `.revert/2026-10-15-预测收口/`（本次收口前的完整 `.cs` + DL 权重文件）。
    6: >
    7: > **⚠ 当天二次变更（2026-10-15 晚）**：用户在 **Win10 机器**实测发现 v6 **甩尾仍明显**
    8: > （"剩下的一个预测在 Win10 上甩尾也比较严重"），拍板 **v6 也退役**，接入用户提供的
    9: > **线性预测**（Chromium `ui/base/prediction/linear_predictor.cc` 同族 + 弧长安全层）；
   10: > 同时**取消毫秒调节**——「预测时长」设置行与 `--predlatency` 撤除，
   11: > 产品里只剩「墨迹预测」**一个开关**。v6 与交付原件备份在
   12: > `.revert/2026-10-15-预测线性接入/`，算法、A/B 与 60Hz 实测见
   13: > [调研-线性预测-Chromium.md](调研-线性预测-Chromium.md)。
   14: 
   15: ## 一、现在**在用**的（2026-10-15 晚起）
   16: 
   17: | 能力 | 开关 | 说明 |
   18: |---|---|---|
   19: | 自绘预测尾（**唯一算法 = 线性预测**，Chromium 同族） | 设置「墨迹预测」（**默认关**，2026-10-16 用户定）/ `--predict2` 开、`--nopredict2` 强关 | `src/InkEngine/Prediction/InkPredictorLinear.cs`；一阶核心 + 弧长截断（最坏偏离 **6px 硬保证**）+ 方向自适应门控；**地平线按刷新率自动缩放**（60Hz=10ms、其余 600/Hz 收在 4~10ms；喂点用每点硬件时标） |
   20: 
   21: （v9.0.8 那一版的「v6 + 预测时长档」已随二次变更退役，见下。）
   22: 
   23: ## 二、已停用清单（退役、不进编译）
   24: 
   25: | # | 功能 | 原开关 | 主要代码 | 停用原因 |
   26: |---|---|---|---|---|
   27: | 1 | 经典 B4（阻尼 + 限幅的线性外推） | `--predengine b4`、`--pred2ms`、`--turndeg` | `Prediction/InkPredictor.cs` | 2026-10-14 真机 A/B 判定"v6 更好"；10-15 用户终测拍板只留 v6 |
   28: | 2 | Google ink-stroke-modeler 移植（置信度派） | `--predengine google` | `Prediction/GoogleInkPredictor.cs` | 修复（接入层丢追赶段 + 三处单位 + γε 校准 + 官方 C++ 对拍三处）后仍决定不采用；"最跟手但无硬上限"不符合"任何情况不甩线"的口径 |
   29: | 3 | DL 预测（v4 前向，权重嵌入） | `--predict3` / `--predict3g` / `--predict3weights` | `Prediction/DlPredictController.cs`、`Prediction/InkDlPredictor.cs`、`Prediction/dlv4/`（~140KB 权重） | 实验档未转正；随收口一起退役（不再压进 exe） |
   30: | 4 | 真实语料评测台（B4 参数档评测） | `--predictdata`（入口 2026-10-05 已注释） | `src/InkTeach/PredictEval.cs` | 评测口径是 B4 时代的参数档；入口早已停用，随收口一并退役 |
   31: | 5 | **改进版 v6**（速度自适应 + 急转软收缩 + 延迟绑定的线性外推） | 当时的「墨迹预测」唯一算法（无独立开关） | `Prediction/InkPredictorV6.cs` | **2026-10-15 晚**：用户 Win10 真机实测"甩尾比较严重"；同日接入线性预测（交付件 A/B：四档延迟下全面不弱于 v6） |
   32: 
   33: ## 三、这次收口同时撤掉的界面/入口
   34: 
   35: | 东西 | 位置（收口前） | 处置 |
   36: |---|---|---|
   37: | 设置行「预测算法」（v6 ⇄ Google） | `InkUi/FullUi.cs` `Row.PredictEngine` | 整行撤除（只剩 v6，没有可切的了） |
   38: | 全局键 `Ctrl+Alt+Shift+P` | `KeyBindings` `CyclePredictEngine` | 撤除；`--keytest` 加了"该组合不在任何作用域"的钉子 |
   39: | 命令行 `--predengine` / `--pred2ms` / `--turndeg` / `--predict3*` | `Engine.cs` 参数解析 | 全部撤除（当时保留 `--predlatency` / `--nopredict2` / `--predict2`；其中 **`--predlatency` 当晚随毫秒调节一并撤除**，后两个 = 「开关」本身，保留） |
   40: | 引擎内三档路由（`PredictEngine`、三份预测器实例、DL 控制器） | `Engine.cs` | 清理为单实例 `_predictorV6`；喂点/取点/复位都只走它 |
   41: | 偏好键 `ui.predictengine` | 设置文件 | 不再读取（旧值留着无害） |
   42: | **（2026-10-15 晚）设置行「预测时长」**（自动 / 10 / 15 / 25） | `InkUi/FullUi.cs` `Row.PredictHorizon` | 整行撤除（毫秒不可调；`--paneltest` 加了"行已撤"钉子） |
   43: | **（2026-10-15 晚）命令行 `--predlatency N`** | `Engine.cs` 参数解析 | 撤除（`--nopredict2` / `--predict2` 保留——那就是"开关"本身） |
   44: | **（2026-10-15 晚）偏好键 `ui.predictms`** | 设置文件 | 不再读取（旧值留着无害） |
   45: 
   46: ## 四、恢复方法（模板）
   47: 
   48: 1. 把 `.revert/2026-10-15-预测收口/src/` 下的文件拷回对应位置
   49:    （`InkEngine/Prediction/` 的四份 `.cs` + `dlv4/`、`InkTeach/PredictEval.cs`）；
   50: 2. `InkEngine.csproj` 的 dlv4 嵌入资源两行加回（见本仓 git 历史 29d78bf 之前的版本）；
   51: 3. `Engine.cs` / `FullUi.cs` / `Ui.cs` / `KeyBindings.cs` / `PanelAndKeys.cs` 的接线：
   52:    以 git 历史为准（收口提交的父提交是 `29d78bf`，其三档版本完整可用）；
   53: 4. 恢复后先跑 `--paneltest`（界面行与循环断言）+ `--tailjumptest --predengine <档>` 验证。
   54: 
   55: ### v6 的恢复（2026-10-15 晚退役）
   56: 
   57: 1. 把 `.revert/2026-10-15-预测线性接入/InkPredictorV6.cs` 拷回 `src/InkEngine/Prediction/`；
   58: 2. 接线按 git 历史恢复——**`eddd802`（tag `v9.0.9`）是 v6 + 「预测时长」档的完整状态**：
   59:    `Engine.cs`（`_predictorV6`、喂点/取点/复位、`--predlatency` 与偏好读取、启动诊断行）、
   60:    `Ui.cs` / `UiHost.cs`（`SetPredictHorizon` 接口）、`FullUi.cs`（`Row.PredictHorizon` 行）、
   61:    `PanelAndKeys.cs`（预测时长链路断言）；
   62: 3. 只想回 v6、不要时长档的话：拷回源码 + 把 `Engine.cs` 里 `_predictor` 的用法换回
   63:    `InkPredictorV6`（API 同名：`Add` / `Predict` / `Reset` / `Count`）即可；
   64: 4. `PredictedPoint` 结构现在住在 `InkPredictorLinear.cs`，两份不要重复定义。
   65: 
   66: ## 五、验收记录（2026-10-15 收口后）
   67: 
   68: - 全量重编：0 警告 / 0 错误（B4/Google/DL 源码不再参与编译）；
   69: - `--paneltest`：283 → （收口后）全部通过（「预测算法」行改为"已撤"断言；「预测时长」四条链路照验）；
   70: - `--keytest`：通过（全局键剩 4 条：穿透 / 退出 / 呼出盘 / 湿墨档位；P 键钉子通过）；
   71: - `--tailjumptest`：通过（唯一档 v6）。

================================================================
### P0.2 Current linear predictor: provenance, A/B vs v6, parameter table
FILE: 记录归档\调研-线性预测-Chromium.md   lines 1-105 of 105
================================================================
    1: # 调研：线性预测（Chromium 同族）+ 弧长安全层（2026-10-15 接入，替代 v6）
    2: 
    3: > 来源：用户 2026-10-15 提供的 `线性预测-Chromium.zip`（`LinearPredictor.cs`，零依赖 /
    4: > Native AOT 直编）。对照 Chromium `ui/base/prediction/linear_predictor.cc`（BSD-3）。
    5: > 交付件与 v6 一起备份在 `.revert/2026-10-15-预测线性接入/`。
    6: > 接入后的产品口径（用户定）：**只有「墨迹预测」一个开关**；**毫秒不可调**（地平线固定
    7: > 21.3ms）；取代 v6（退役原因：用户 Win10 真机实测甩尾明显）。
    8: 
    9: ## 一、算法（交付件口径）
   10: 
   11: | 部分 | 内容 |
   12: |---|---|
   13: | 核心 | **一阶**：`p(t) = p0 + v·t`（v 由最近两点算，用点自己的时标）；`p(t) = p0+v·t+½at²` 是 Chromium 原式，**默认不用**——交付件 A/B：一阶·无限幅 消除率 58.8% / 横向偏离最大 53.84 / 闪烁 4.22；二阶 8.7% / **153.35** / 11.74（a 由速度差分、噪声极大；Chromium 能用是因为前面还有 one-euro filter）。想要原式：`UseAcceleration = true` |
   14: | 预测点铺法 | 按真实采样间隔铺满地平线（**末点必落在 21.3ms**）、最多 8 个点 |
   15: | 安全层 ① 径向限幅 | `MaxDistance = 12px`：每个点沿"笔尖→该点"射线压到半径内 |
   16: | 安全层 ② **弧长截断** | `ArcCap = 6px`：从笔尖起沿预测折线累积长度、超过就在该段内切断——**保留形状、只砍总长**。这就是"最坏偏离 6px 硬保证"的来源（交付件实测 6→7px 是悬崖：极端场景可见甩尾 3.4%→13.5%） |
   17: | 安全层 ③ 方向自适应 | 最近 4 段方向变化的 EMA（`DirEmaA=0.3`）；超过 `DirThresh=0.35 rad/段` 后按 `DirAdaptive=4` 线性收缩弧长上限；`DirFloor=0` = 极不稳时直接不预测。正常板书（实测 0.03~0.32）不触发 |
   18: | 断笔 | 相邻采样间隔 > `MaxGapMs = 40ms` 重置（同 v6 口径） |
   19: 
   20: 交付件自带 A/B（625 条轨迹，四档延迟 15/21.3/30/60ms 结论一致，vs v6）：
   21: 
   22: | 指标 | 线性（本版） | v6 |
   23: |---|---|---|
   24: | 延迟消除率 | 42.0 | 41.9 |
   25: | 感知滞后 p95 | 22.66 | 23.36 |
   26: | 偏离 p95 | 1.59 | 2.25 |
   27: | 偏离最大 | **6.00** | **6.00**（同为硬保证） |
   28: | 可见甩尾率 | 0.04% | 0.13% |
   29: | 方向夹角 95 | 32.2° | 56.8° |
   30: | 尾端闪烁 | 2.72 | 2.85 |
   31: | 不预测帧 | 7.8% | 2.2%（唯一代价） |
   32: 
   33: ⇒「一阶核心 + 弧长截断 + 方向自适应门控」约 1/5 代码量、全面不弱于 v6。
   34: 
   35: ## 二、接入方式（与本引擎的接口）
   36: 
   37: - 喂点：`AddPointCleaned` 里 `_predictor.Add(x, y, NowMs)`（与 v6 相同的单调时钟口径）；
   38: - 取点：`UpdatePredictTail`（每帧）`_predictor.Predict(_predBuf)` → 偏移 → **显示层限速**（未动）；
   39: - 开关：`PredictTailEnabled`（设置「墨迹预测」/ `--nopredict2` / `--predict2`）；
   40: - 抬笔 / 换笔 / 换档 → `ResetPredictTail()`；
   41: - 委托轨迹（湿墨）活跃时偏移 ×0.35（`--wetpred`）——沿用 v6 时代规则，未动。
   42: 
   43: ## 三、60Hz 表现（本机即 60Hz，全链路实测）
   44: 
   45: **本机实测：2520×1680 @ 60Hz**（`EnumDisplaySettings` 读回）——这套自检本来就是
   46: 60Hz 节奏上跑的。三段与刷新率相关的账：
   47: 
   48: 1. **预测本身与刷新率无关**：喂点、地平线、安全层全部用"毫秒 + 像素"，60/90/120Hz 同款；
   49: 2. **显示层限速按 px/ms 标定**（`UpdatePredictTail`：伸 0.20 / 缩 0.11 / 失效快收 0.72）：
   50:    - 60Hz 每帧预算 = 伸 **3.3px** / 缩 1.8px / 快收 12px；
   51:    - 6px 弧长顶：从 0 到顶 ≈ 1.8 帧（≈30ms）——下笔两个刷新周期内尾就到满；
   52: 3. **60Hz 专项实测**（`--tailjumptest`，合成鼠标突发节奏，本机 60Hz 全链路）：
   53: 
   54: | 指标 | 实测 | 判据/说明 |
   55: |---|---|---|
   56: | 急转 75° 旧方向残留 | **1.6px** | 要求 ≤4（v6 时代的同一钉子） |
   57: | 往前跳最大 | **36.0px/帧** | = 步长 30 + 弧长顶 6，正好设计上限（判据 ≤40） |
   58: | 往后退 | **0 次** | "突突跳"的正身，必须 ~0 |
   59: | 墨前沿−报点 | 平均 **4.9~5.0px** / 最大 **6.0px** | 尾几乎总吃满 6px 硬顶（两次运行） |
   60: | 预测尾激活 | **87/103 帧** | 采样 34Hz 的突发鼠标节奏下 |
   61: 
   62: **`--noisy` 节奏（间隔 6~41ms、步长 2~34px 随机，更像真鼠标）与 v6 基线对照**（同机同日）：
   63: 
   64: | 指标 | 线性（新） | v6（9.0.9） |
   65: |---|---|---|
   66: | 回缩次数 | 6（最大 3px） | 8（最大 3px） |
   67: | 明确回退（>3px） | **0** | 0 |
   68: | 单帧前跳最大 | 39px | 39px |
   69: | 墨前沿−报点 | 平均 3.6 / 最大 6.0px | 平均 3.7 / 最大 6.0px |
   70: | 预测尾激活 | 82/111 帧 | 85/110 帧 |
   71: 
   72: ⇒ 抖动节奏下的小回退（≤3px）是**尾长随速度抖动调整**的固有现象（v6 也有、还更多），
   73: 不是"突突跳"；`--tailjumptest` 的 noisy 判据据此改为"**>3px 的明确回退 ≤2**"
   74: （默认节奏维持"回缩 ≤2"，两者实测都是 0）。
   75: 
   76: **解读**：60Hz 下"每帧要补的墨"是 3.3px 量级，6px 的顶两层就够——不会出现
   77: "尾巴慢慢爬"；实测量到的 36px 单帧位移正好等于设计上界，说明限速没有被 60Hz 拉爆。
   78: 
   79: ## 四、参数表（当前生效值）
   80: 
   81: | 参数 | 值 | 含义 | 何时动 |
   82: |---|---|---|---|
   83: | `HorizonMs` | **按刷新率自动缩放**（2026-10-16 起）：`clamp(0.6 × 帧周期ms, 4, 10)`——60Hz=10ms / 90Hz≈6.7ms / 120Hz=5ms | 预测地平线：对"本机端到端延迟"的近似 | 产品里**不可调**（用户定）；口径"宁可少补、不要多补"——**慢写段的尾会更短更保守；高速段可见长度由弧长顶决定、基本不变** |
   84: | `UseAcceleration` | false | 一阶 | 一般不动 |
   85: | `MaxDistance` | 12 | 径向限幅 | 备胎（被弧长顶统治） |
   86: | `ArcCap` | **6** | 弧长截断 | **最关键旋钮**：0 = 纯 Chromium（无硬保证）；8 更跟手但最坏偏离变 12（需配 `DirAdaptive=2, DirFloor=2`） |
   87: | `DirAdaptive` / `DirThresh` / `DirFloor` | 4 / 0.35 / 0 | 方向不稳收缩 | 乱涂/锯齿场景的安全阀 |
   88: | `MaxPoints` / `MaxGapMs` | 8 / 40 | 铺点数 / 断笔 | 与 v6 同口径 |
   89: 
   90: ## 五、怎么复现（验证命令）
   91: 
   92: - `--predlinetest`——**纯算法自检**（12 项，不需要真笔/屏幕）：弧长硬保证 ≤6px（跨速度）、
   93:   地平线 21.3ms、急转沿新方向、方向门控不预测、断笔重置、出厂参数钉子；
   94: - `--tailjumptest`（默认节奏）/ `--tailjumptest --noisy`（忽大忽小 + 间隔不齐）/
   95:   `--tailjumptest --off`（关预测对照）——看"往前跳 / 往后退 / 墨前沿−报点"三行；
   96:   判据分档：默认"回缩 ≤2"、noisy"明确回退（>3px）≤2"（依据见上一节 v6 基线对照）；
   97: - `--paneltest`——设置页只剩「墨迹预测」一行的断言；「预测时长」行"已撤"钉子；
   98: - `--pdmetrics <语料> --sweep`——弧长 cap（0/3/6/9/12）离线对照（语料见 `tools/datasets/`）。
   99: 
  100: ## 六、与 v6 的关系 / 恢复
  101: 
  102: - 换的理由：用户 Win10 机器实测 **v6 甩尾仍明显**；交付件 A/B 四档延迟下线性版全面不弱
  103:   且方向夹角大幅更好（32.2° vs 56.8°）——这正是"甩尾"的直接相关指标。
  104: - 恢复 v6 / 恢复「预测时长」档：步骤见
  105:   [已停用-预测算法收口.md](已停用-预测算法收口.md)（含 `eddd802` 这个完整状态点）。

================================================================
### P0.3 Prediction tail: principles and known pitfalls
FILE: 记录归档\调研-预测尾-原理与注意点.md   lines 1-150 of 150
================================================================
    1: # 调研：预测尾（B4）的原理与注意点
    2: 
    3: > ⚠ **2026-10-11 更正（委托墨迹轨迹）**：本文中"本机系统不渲染委托墨迹轨迹／轨迹只认真笔／`--syswet` 完全无墨"一类表述**已过时**——
    4: > 轨迹已于 2026-10-11 实测跑通（笔/鼠标/触摸都在画；此前不画的根因＝缺"挂视觉树＋每帧结账"两步），并随 **9.0.6** 发布；
    5: > 它画的只是"还没上屏的一小段"，湿墨主体仍为自绘。详见《实测-委托墨迹轨迹-2026-10-11.md》与《调研-系统墨迹两条路线-委托轨迹与桌面宿主.md》。
    6: > 下文旧表述以这两篇为准。
    7: 
    8: 日期：2026-10-08　　状态：**已落地（2026-10-08 晚）** —— 两处修复＋自检已实现并通过（`--dwelltest` 44/44 ✓ `--tailjumptest` 急转项 PASS ✓）；AOT 候选构建已放进 `试装-图片PDF批注`；**等真机复测**（鼠标拖端点 + 学校急转）。
    9: 
   10: > **背景**：v8.11.0（预测尾默认开）暴露两个真机现象——
   11: > ① **"拖端点飘出第二条线段"**（鼠标：停顿变直线 → 手不松继续转圈 → 多出一条线段**慢慢长回"变直线时的原始位置点"**、**松手即消失**）；
   12: > ② **"快写急转偶发跳一下"**（学校大屏 + 手写板）。
   13: >
   14: > 算法与参数证据见既有两份，本文不重复：**`调研-压感与预测-原理.md`**（模型、失效条款、真实数据扫参）、
   15: > **`调研-压感数据与墨迹预测.md`**（微软/安卓/开源方案盘点、设备差异）。
   16: > 本文只补：**这两个故障的原理级解剖 + "以后做预测必须盯住什么"的清单**。
   17: 
   18: ---
   19: 
   20: ## 〇、三句话
   21: 
   22: 1. 两个毛病**都不是"预测算法不够好"**：一个是**状态归属**（换笔没清），一个是**失效边界**（急转门槛 + 回收速率）。
   23: 2. 借鉴别人**可以，而且一直在借**（现在这套就是 Chromium 那族）；但"换用别人的算法"**一个坑都躲不掉**——
   24:    他们的实现同样靠一圈**工程规矩**撑着（只在接触时预测、单笔限制、失效重置、真实数据一到就替换预测）。
   25: 3. 结论：**先把规矩立全、自检补齐，再谈升级模型**。升级拐点 = "直线/缓弯都已经干净、唯独复杂笔势不满意"（现在还没到）。
   26: 
   27: ---
   28: 
   29: ## 一、原理速览（为什么要有尾、尾是什么）
   30: 
   31: - 屏幕一帧不可压（60Hz=16.7ms）：只画"已经收到的点"，墨永远落后笔尖 **≥1 帧**。
   32:   预测 = 把"这一帧之后笔尖大概会在哪"也算出来一起画，让**墨的末端回到"现在"**。
   33: - 我们的预测**只做"显示尾"**（B4）：独立几何、每帧重建、**不进文档/不进命中/不进撤销/不进存档**；
   34:   长度按"像素限速"平滑（**伸 ~2.2px/帧、收 ~1.2px/帧**，防"笔头跳跃"）。
   35: - 安卓官方文档把规矩的核心一句话说透了（AndroidX `MotionEventPredictor`）：
   36:   > **预测数据是估计值；真实数据一到，预测就必须被替换掉。**
   37:   （"Predicted data must be replaced with actual MotionEvent data once it is received."）
   38: - 历史数据也说明"模型不是瓶颈"：我们用 48.7 万真实采样点扫过参数——阻尼 0.8 之下，
   39:   二阶线性外推 10ms 地平线能吃掉 **~58%** 的滞后；**速度平滑反而降精度**（0.7 平滑掉到 37%）。
   40:   "再聪明的模型"换来的边际收益，远小于把状态和边界管干净。
   41: 
   42: ---
   43: 
   44: ## 二、故障①："拖端点飘出第二条线段" = 状态归属错误（已定案）
   45: 
   46: 时间线（鼠标、一按到底）：
   47: 
   48: | 时刻 | 发生了什么 | 预测器状态 |
   49: |---|---|---|
   50: | 画线中 | 自由笔迹逐点喂预测器（`_predictor.Add`） | 跟着手绘走 ✓ |
   51: | **停顿 → 变直线** | `ActiveStroke` 从手绘**换成图形**；预测器**没有复位** | **留在"旧笔迹"的末点/速度** ✗ |
   52: | 手不松、转圈拖端点 | 每帧 `UpdatePredictTail`：offset = 预测点 − **图形当前末点** = "图形末端 → 旧原点"的整段矢量；长度按 2.2px/帧**慢慢长过去** | 一直用旧状态 ✗ |
   53: | 松手 | 收笔，`ActiveStroke` 清空 → 尾整个消失 | — |
   54: 
   55: - 用户描述**逐字吻合**："多出来的那条会慢慢回到变直线的原始位置点"（= 尾按限速长回旧原点）、"松手以后就消失了"（= 收笔清尾）。
   56: - 照片里的"Λ" = **真线 + 这条错位尾**；胶囊"α=38.5° 长 524"是**真线**的正常读数。
   57: - **原理级病灶：状态归属**。预测器（记着"上一笔"）与"当前活笔"（已经换人）**脱钩**。
   58: - 为什么以前没露头：预测尾 8.11.0 才默认开；**"尾巴 × 停顿成型拖端点"**这个交叠场景从未被测过
   59:   （DwellProbe 只查角度/长度**数值**，不查"这一帧该不该画尾"）。
   60: - **教训（升级为规矩，注意点①）**：
   61:   > 凡"**每帧读上一笔/活笔状态**"的子系统（预测尾、系统墨迹轨迹、读数锚点……），
   62:   > 在**任何换笔路径**（起笔、收笔、**停顿成型**、图形工具接管、取消/丢捕获）都必须**清或接管**。
   63:   > 换笔路径要**枚举**，一条条挂复位 + 自检断言。
   64: 
   65: ---
   66: 
   67: ## 三、故障②："急转跳一下" = 失效边界太松（原理拆解）
   68: 
   69: 三个因素叠加，**都在我们自己的实现里，不在别人的模型里**：
   70: 
   71: 1. **门槛太松**：目前只在**完全反向**（转角 >90°，点积 <0）时丢速度；
   72:    60~90° 的急转**不丢**，继续按旧速度+平滑方向外推 → 旧方向多伸一小截。
   73: 2. **失效时旧偏移不清**：`Predict` 返回 0 时，`_tailOffsets` 仍是上一帧的（方向 = 旧方向），
   74:    尾巴照旧按旧方向画。
   75: 3. **回收太慢**：把尾巴收回只有 1.2px/帧（90Hz≈108px/s）一条速率 → 残留要十几帧才缩完，
   76:    看起来就是"跳/甩一下"。
   77: 
   78: **这是公认难点，不是一个实现没做好**（旁证）：
   79: 
   80: | 出处 | 为"急转"做的事 |
   81: |---|---|
   82: | Chromium 线性预测器 | 反向检测丢速度 + 预测硬上限 25ms（"超过会抖/方向错乱"） |
   83: | AOSP `MotionPredictor` | 输出改用**极坐标（r, φ）**——急转时比笛卡尔坐标稳；另带 jerk 跟踪 + 定间隔重采样 |
   84: | （2024~25 专利，三星等） | 训练目标直接以**角度误差**为主（"minimize angular error"）+ 极坐标 + 按"当前状态"选模型 |
   85: 
   86: **修法（待拍板，注意点②③）**：急转门槛分级（>90° 丢 + 加 ~60° 档、参数化，真机调区间 50°~75°）
   87: + **失效即快收**（伸出/回收速率分离：伸出保持平滑，回收几帧内完成）+ `--tailjumptest` 补"快写急转"用例。
   88: 
   89: ---
   90: 
   91: ## 四、"能借鉴别人的吗"——可以；盘点与拐点
   92: 
   93: | 方案 | 是什么 | 对我们的意义 |
   94: |---|---|---|
   95: | **Chromium 线性预测器** | 一阶/二阶 + 失效条款 | **就是现在这套的出处**，继续用 |
   96: | Chromium 卡尔曼 / 最小二乘变体 | 同 repo 另两个预测器 | 对我们 10ms 级的显示尾，收益不明显、调参变多 |
   97: | 安卓 `MotionEventPredictor`（库） | **卡尔曼滤波**实现（AndroidX；U+ 系统 API **只支持笔**） | 值得读"状态/工具判断"的写法；**架构参考** |
   98: | AOSP `MotionPredictor`（TFLite） | 极坐标 + jerk + 连压力一起预测 | **设计值得抄**（尤其极坐标对付急转）；整包搬运 = 数量级成本 + 新依赖，暂不 |
   99: | 1€ 滤波 | 平滑（不是预测） | 我们已按需用在速度平滑（笔 0.4 / 鼠标 0.6，是抗抖取舍，数据说明它会降"吃到"） |
  100: | perfect-freehand / stabilizer 类 | 平滑/宽度，**不预测** | 不相关 |
  101: 
  102: **升级判据（写死在这里，免得跟风）**：
  103: 1. 先把 §五 的清单做完、三个环境（手写板 ink 开/关、学校大屏）尾巴都干净；
  104: 2. 若那时"直线/缓弯已经无感、唯独**复杂笔势**还不满意"→ 才考虑升级；
  105: 3. 升级顺序：**先抄设计**（极坐标 r/φ + 定间隔重采样 + jerk，1~2 天、无新依赖）→ 最后才考虑 TFLite（数量级成本）。
  106: 4. 别忘了：**任何模型都要配同一圈规矩**（失效、状态、替换）——AOSP 也一样，规矩漏一处就是又一个"Λ"。
  107: 
  108: **"那接微软的预测器/整套墨迹呢？"（2026-10-08 用户再问，结论不变，实测账见 `调研-压感数据与墨迹预测.md` §五/§七）**：
  109: 
  110: | 微软那条 | 实测结论 | 为什么不接 |
  111: |---|---|---|
  112: | `PointerPredictor`（WinAppSDK） | **C# 里拿不到入口**（`InputPointerSource` 只有 `GetForIsland`，要么改窗口模型成 ContentIsland、要么写 C++ shim）；且它只认系统指针流，**喂不进我们的压感**；它本身也只是 15ms 默认的线性外推级 | 收益（一个预测点）我们自己 50 行同族已实现；代价（改架构/加原生层）远大于收益 |
  113: | `CoreInkPresenterHost`（整套湿墨） | **探针实测可行**（裸覆盖层窗口能收到笔、画出墨、`PredictionTime` 可写 15ms）；代价实测 +3.9MB 私有 / +22MB 工作集、冷启动 +190ms | ①**接管的设备输入我们一条收不到**（对照实测：22 条窗口消息 → 0 条），"三种环境都要好"直接破功 ②合成根被占：我们的 DComp+flip 交换链不能再挂同一 HWND，合并=**表达层重写** ③内部（帧配速/脏区/缓存）**碰不到**——恰好是 1.9ms/万笔、Present 0.31ms 那些优化所在 ④"只借压感"不成立（压感是它管线内部一环，不是独立服务） |
  114: | 湿墨委托轨迹（已用） | 已在用（逐点 radius 表达粗细） | **保留**：它在能用它的设备上=白赚低延迟；在用户手写板上不渲染（实测）→ 功能层自绘兜底 |
  115: 
  116: **一句话**：微软的"**地基**"（DComp/DWM 一帧上屏、`WM_POINTER`、Direct2D/DWrite）我们**已经用足**；
  117: 微软的"**房东**"（InkPresenter 那套输入→建模→渲染一条龙）**不接**——那等于把输入主权、表达层和优化深度全部交出去。
  118: 接微软的净优势只存在于一种前提：**将来产品变成"微软体系内的一个墨迹应用"**（不盖别的程序、不要自己的对象模型）——那是另一个产品。
  119: 
  120: ---
  121: 
  122: ## 五、注意点清单（后续实现/验收照这条查）
  123: 
  124: 1. **生命周期（故障①）**：预测状态以"当前活笔"为界——起笔复位 / 收笔清 / **换笔立即复位** / 丢捕获清；
  125:    换笔路径**枚举**（停顿成型、图形工具、取消、工具切换…），逐条挂复位 **+ 自检断言**（如：成型/拖动期间 `PredictTailActive == false`）。
  126: 2. **失效快收（故障②）**：预测无效（反向/急转/慢速/断笔/换笔）时，尾巴**几帧内收回**；
  127:    伸出（可平滑）与回收（要快）**分开定速率**，不许"旧方向的尾巴留在屏幕上慢慢缩"。
  128: 3. **急转分级**：>90° 丢（已有）→ 增加 ~60° 档；阈值**参数化**，真机验收区间 50°~75°（学校板 + 90Hz 机各看一遍）。
  129: 4. **只画显示**（已有）：不进文档/命中/撤销/存档；颜色、宽度与笔身**同源**；短尾（<2px）不画。
  130: 5. **脏区含尾**（已有）+ **熄尾也要擦**：复位/收笔/换笔那一帧，把**旧尾所在位置**算进脏区（这次 bug 的另一半：尾"消失"那几帧的旧像素）。
  131: 6. **时钟与采样**：统一单调时钟；断笔阈值 40ms（鼠标兼容路突发间隔 ~30ms 的由来）；
  132:    鼠标路速度平滑 0.6 / 笔路 0.4 是"抗抖 vs 精度"的**工程取舍**（有数据支撑，别忘它降吃到）。
  133: 7. **速率按时间定义，别按帧**：2.2px/帧在 90Hz=198px/s、60Hz=132px/s——**学校机观感不同**；
  134:    实现时改成 px/ms（或按刷新率换算）。
  135: 8. **数据说话**：能扫数据的参数不猜（阻尼 0.8 的来历）；**手感最终只认真机三环境验收**。
  136: 9. **借鉴照抄规矩，不照抄公式**：先在本文档更新规矩 → 再动代码；每加一条规矩，配一条自检。
  137: 
  138: ---
  139: 
  140: ## 六、来源
  141: 
  142: **本仓库**：`调研-压感与预测-原理.md`（模型/失效条款/参数扫描）、`调研-压感数据与墨迹预测.md`（微软/安卓/开源盘点）、
  143: `计划-底层手感-四项（反折-平滑-分配-预测）.md`（B4 落地与真机记录）。
  144: 
  145: **外部（2026-10 复核）**：
  146: - AndroidX `MotionEventPredictor`（卡尔曼库；"预测即替换"）：<https://developer.android.com/reference/androidx/input/motionprediction/MotionEventPredictor>
  147: - Android stylus 高级特性（MotionEvent 轴数据 / 预测点包含 pressure/tilt）：<https://developer.android.com/develop/ui/compose/touch-input/stylus-input/advanced-stylus-features>
  148: - 三星等"STYLUS TRAJECTORY PREDICTION"专利族（极坐标 + 角度误差优先 + 定间隔重采样 + 按状态选模型）：EP4485153A1 / US20250004577A1
  149: - Chromium 线性预测器（既引）：`ui/base/prediction/linear_predictor.cc`
  150: - AOSP `MotionPredictor`（既引）：`frameworks/native/libs/input/`

================================================================
### P1.1 Pen input: coalesced samples + hardware timestamps + pressure backfill
FILE: src\InkEngine\Input\PenInput.cs   lines 1-173 of 173
================================================================
    1: using System.Runtime.InteropServices;
    2: 
    3: namespace InkEngine;
    4: 
    5: /// <summary>
    6: /// 一个指针采样点。**压感与倾角都可能是"设备根本不报"**，所以这里用
    7: /// <see cref="HasPressure"/> 把"没有压感"和"压力为 0"分开——这两件事以前是混着的
    8: /// （老写法 `pressure &lt;= 0.01 → 0.5`）。
    9: /// </summary>
   10: internal struct PenSample
   11: {
   12:     public float X, Y;        // 屏幕像素（虚桌面坐标）
   13:     public float Pressure;    // 0..1；HasPressure=false 时是占位中值，不代表真实压力
   14:     public int TiltX, TiltY;  // -90..+90（设备不报时是 0）
   15:     public uint Rotation;     // 0..359（笔身扭转）
   16:     public bool HasPressure;  // penMask & PEN_MASK_PRESSURE
   17:     public bool InContact;    // POINTER_FLAG_INCONTACT
   18:     public double TimeMs;     // 换算到引擎时钟的毫秒（用于速度和预测）
   19: }
   20: 
   21: /// <summary>
   22: /// 读一条指针消息里的**全部**采样点。
   23: ///
   24: /// 为什么需要它：系统会把来不及投递的移动**合并**成一条消息，只取最新那一点
   25: /// 等于把采样率砍半（我们自己实测过：注入 140 Hz，应用只收到约 60 条消息）。
   26: /// 官方给的接口是 <c>GetPointerPenInfoHistory</c>，它一次返回这条消息里所有被合并的输入。
   27: ///
   28: /// 三个必须照做的细节（都来自官方 Remarks）：
   29: /// 1. **倒序**返回（最新的在第一行）→ 这里反转成时间序；
   30: /// 2. 必须在**当前这条消息**还"新鲜"的时候取（我们的 WndProc 里同步取，天然满足）；
   31: /// 3. 缓冲不够时函数**成功**但只给最近的几条 → 先按 historyCount 开缓冲，这里固定 64 条够用。
   32: /// </summary>
   33: internal sealed class PenSampleBuffer
   34: {
   35:     public const int MaxSamples = 64;
   36: 
   37:     private readonly PenSample[] _items = new PenSample[MaxSamples];
   38:     private readonly Native.POINTER_PEN_INFO[] _penInfo = new Native.POINTER_PEN_INFO[MaxSamples];
   39: 
   40:     /// <summary>本次读到的采样点数（时间序）。</summary>
   41:     public int Count { get; private set; }
   42: 
   43:     /// <summary>系统报的合并点数（≥ Count；等于"本来该有几条消息"）。</summary>
   44:     public int HistoryCount { get; private set; }
   45: 
   46:     /// <summary>这批点里有没有任何一点带**有效**压感（设备级判断，不是看数值）。</summary>
   47:     public bool AnyPressure { get; private set; }
   48: 
   49:     /// <summary>最近一点的倾角/旋转有没有有效值。</summary>
   50:     public bool HasTilt { get; private set; }
   51: 
   52:     /// <summary>
   53:     /// **缺压回填**的基准：个别事件不带 `PEN_MASK_PRESSURE` 时沿用上一次有效压力
   54:     /// （Xournal++ 压力管线口径：*"Use the last recorded pressure value then"*）。
   55:     /// 起笔时由 <see cref="BeginStroke"/> 复位成 0.5——设备从不报压力时行为与以前逐字一致。
   56:     /// </summary>
   57:     private float _lastValidPressure = 0.5f;
   58: 
   59:     /// <summary>起笔时调用：把缺压回填的基准复位（新一笔不该继承上一笔的压力）。</summary>
   60:     public void BeginStroke() => _lastValidPressure = 0.5f;
   61: 
   62:     /// <summary>相邻采样点的平均间隔（毫秒）；只有一个点时是 0。</summary>
   63:     public double MeanIntervalMs { get; private set; }
   64: 
   65:     /// <summary>失败原因（诊断用）。</summary>
   66:     public string Note { get; private set; } = "";
   67: 
   68:     public PenSample this[int i] => _items[i];
   69:     public PenSample Last => _items[Count - 1];
   70: 
   71:     /// <summary>
   72:     /// 读一条 PT_PEN 消息的全部采样点。
   73:     /// </summary>
   74:     /// <param name="pointerId">WM_POINTER 消息里的 pointer id</param>
   75:     /// <param name="nowMs">引擎时钟里"当前这一刻"（最新一点就锚在这里）</param>
   76:     /// <param name="msgQpc">收到这条消息时的 QPC（用来判断硬件时标可不可信）</param>
   77:     /// <returns>读到的点数；0 表示这次没法用（调用方退回逐点的老路）</returns>
   78:     public int Read(uint pointerId, double nowMs, ulong msgQpc)
   79:     {
   80:         Count = 0;
   81:         HistoryCount = 0;
   82:         AnyPressure = false;
   83:         HasTilt = false;
   84:         MeanIntervalMs = 0;
   85:         Note = "";
   86: 
   87:         uint entries = MaxSamples;
   88:         if (!Native.GetPointerPenInfoHistory(pointerId, ref entries, _penInfo))
   89:         {
   90:             Note = "GetPointerPenInfoHistory 失败 err=" + Marshal.GetLastWin32Error();
   91:             return 0;
   92:         }
   93: 
   94:         HistoryCount = (int)entries;
   95:         int n = (int)Math.Min(entries, (uint)MaxSamples);
   96:         if (n <= 0) { Note = "没有采样点"; return 0; }
   97: 
   98:         // 倒序 → 时间序：数组里 [0] 是最近的，我们要 [0] 是最早的。
   99:         for (int i = 0; i < n; i++)
  100:         {
  101:             ref readonly var src = ref _penInfo[n - 1 - i];
  102:             ref var dst = ref _items[i];
  103: 
  104:             // D1 亚像素（`--himetric`）：优先用 himetric 映射出小数像素；
  105:             // 设备不报/拿不到设备矩形时逐点退回整数像素（行为与以前一致）。
  106:             int pixX = src.pointerInfo.ptPixelLocationX;
  107:             int pixY = src.pointerInfo.ptPixelLocationY;
  108:             if (!InputPrecision.TryMap(src.pointerInfo.sourceDevice,
  109:                                        src.pointerInfo.ptHimetricLocationX,
  110:                                        src.pointerInfo.ptHimetricLocationY,
  111:                                        pixX, pixY, out float mappedX, out float mappedY))
  112:             {
  113:                 mappedX = pixX;
  114:                 mappedY = pixY;
  115:             }
  116:             dst.X = mappedX;
  117:             dst.Y = mappedY;
  118:             dst.HasPressure = (src.penMask & Native.PEN_MASK_PRESSURE) != 0;
  119:             dst.InContact = (src.pointerInfo.pointerFlags & Native.POINTER_FLAG_INCONTACT) != 0;
  120:             if (dst.HasPressure)
  121:             {
  122:                 dst.Pressure = Math.Clamp(src.pressure / 1024f, 0f, 1f);
  123:                 _lastValidPressure = dst.Pressure;
  124:             }
  125:             else
  126:             {
  127:                 // 缺压回填（Xournal++ 口径）：沿用上一次有效压力，而不是给 0.5 让笔画中间凹一下。
  128:                 dst.Pressure = _lastValidPressure;
  129:             }
  130:             dst.Rotation = (src.penMask & Native.PEN_MASK_ROTATION) != 0 ? src.rotation : 0;
  131:             dst.TiltX = (src.penMask & Native.PEN_MASK_TILT_X) != 0 ? src.tiltX : 0;
  132:             dst.TiltY = (src.penMask & Native.PEN_MASK_TILT_Y) != 0 ? src.tiltY : 0;
  133:             dst.TimeMs = nowMs;
  134: 
  135:             AnyPressure |= dst.HasPressure;
  136:             HasTilt |= dst.Rotation != 0 || dst.TiltX != 0 || dst.TiltY != 0;
  137:         }
  138: 
  139:         // 时间：用每一点自带的硬件时标（QPC）算相对间隔，最新一点锚在 nowMs。
  140:         // 时标不可信（合成输入常见）时全部给同一个时间——预测器会因为"间隔为 0"自动放弃预测。
  141:         ulong newest = _penInfo[0].pointerInfo.PerformanceCount;
  142:         bool stampsOk = StampUsable(newest, msgQpc);
  143:         if (stampsOk)
  144:         {
  145:             for (int i = 0; i < n; i++)
  146:             {
  147:                 ulong stamp = _penInfo[n - 1 - i].pointerInfo.PerformanceCount;
  148:                 _items[i].TimeMs = StampUsable(stamp, msgQpc)
  149:                     ? nowMs - Qpc.Ms(stamp, newest)
  150:                     : nowMs;
  151:             }
  152:             if (n > 1)
  153:             {
  154:                 double span = _items[n - 1].TimeMs - _items[0].TimeMs;
  155:                 MeanIntervalMs = span > 0 ? span / (n - 1) : 0;
  156:             }
  157:         }
  158:         else
  159:         {
  160:             Note = "硬件时标不可用（间隔未知）";
  161:         }
  162: 
  163:         Count = n;
  164:         return n;
  165:     }
  166: 
  167:     /// <summary>
  168:     /// 和引擎里那条延时探针同一个口径：非零、不晚于收到时刻、且在 2 秒以内。
  169:     /// （合成输入上它可能是 0，直接减会得到荒谬的数。）
  170:     /// </summary>
  171:     private static bool StampUsable(ulong stamp, ulong msgQpc)
  172:         => stamp != 0 && msgQpc != 0 && stamp <= msgQpc && (msgQpc - stamp) * Qpc.TicksToMs < 2000.0;
  173: }

================================================================
### P1.2 Mouse/touch input: coalesced samples, same timestamp discipline
FILE: src\InkEngine\Input\PointerInput.cs   lines 1-143 of 143
================================================================
    1: using System.Runtime.InteropServices;
    2: 
    3: namespace InkEngine;
    4: 
    5: /// <summary>
    6: /// 一个**非笔**指针（鼠标 / 触摸）的采样点。
    7: ///
    8: /// 和 <see cref="PenSample"/> 的区别只有一个：`POINTER_INFO` 里没有 `penMask`，
    9: /// 所以既没有压感也没有倾角。为了让下游（渲染、存档）拿到的结构与笔那条路一致，
   10: /// 这里给压力填 **0.5 占位**——这正是 WPF 对"无压感设备"的口径
   11: /// （`StylusPoint.PressureFactor` 默认 0.5，见 调研-压感数据与墨迹预测.md 第八节），
   12: /// 而 <see cref="HasPressure"/> 恒为 false，把"设备不报压感"这件事说清楚。
   13: /// </summary>
   14: internal struct PointerSample
   15: {
   16:     public float X, Y;        // 屏幕像素（虚桌面坐标）
   17:     public float Pressure;    // 恒为 0.5（占位，不是真实压力）
   18:     public bool HasPressure;  // 非笔设备恒为 false
   19:     public bool InContact;    // POINTER_FLAG_INCONTACT
   20:     public double TimeMs;     // 换算到引擎时钟的毫秒（用于速度和预测）
   21: }
   22: 
   23: /// <summary>
   24: /// 读一条**鼠标 / 触摸**消息里的**全部**采样点。
   25: ///
   26: /// 为什么需要它：系统会把来不及投递的移动**合并**成一条消息，这条规则对鼠标和触摸
   27: /// 一样成立。以前只有笔那条路读了合并点（见 `Input/PenInput.cs`），鼠标和触摸
   28: /// 一条消息只取最新那一个——而"手写板没开 Windows Ink"时设备正是以 `PT_MOUSE`
   29: /// 上报的，于是快写时轨迹被静默抽稀，预测也因为"每帧只有一个点"算不准速度。
   30: ///
   31: /// 官方给非笔指针的接口是 <c>GetPointerInfoHistory</c>，语义与 `GetPointerPenInfoHistory`
   32: /// 完全一致（都是"取当前这条消息里被合并的输入"、都**倒序**返回、缓冲不够时
   33: /// **成功但只给最近的几条**），所以这里的读法照抄笔那一份。
   34: /// </summary>
   35: internal sealed class PointerSampleBuffer
   36: {
   37:     public const int MaxSamples = 64;
   38: 
   39:     private readonly PointerSample[] _items = new PointerSample[MaxSamples];
   40:     private readonly Native.POINTER_INFO[] _info = new Native.POINTER_INFO[MaxSamples];
   41: 
   42:     /// <summary>本次读到的采样点数（时间序）。</summary>
   43:     public int Count { get; private set; }
   44: 
   45:     /// <summary>系统报的合并点数（≥ Count；等于"本来该有几条消息"）。</summary>
   46:     public int HistoryCount { get; private set; }
   47: 
   48:     /// <summary>相邻采样点的平均间隔（毫秒）；只有一个点时是 0。</summary>
   49:     public double MeanIntervalMs { get; private set; }
   50: 
   51:     /// <summary>失败原因（诊断用）。</summary>
   52:     public string Note { get; private set; } = "";
   53: 
   54:     public PointerSample this[int i] => _items[i];
   55: 
   56:     /// <summary>
   57:     /// 读一条非笔指针消息的全部采样点。
   58:     /// </summary>
   59:     /// <param name="pointerId">WM_POINTER 消息里的 pointer id</param>
   60:     /// <param name="nowMs">引擎时钟里"当前这一刻"（最新一点就锚在这里）</param>
   61:     /// <param name="msgQpc">收到这条消息时的 QPC（用来判断硬件时标可不可信）</param>
   62:     /// <returns>读到的点数；0 表示这次没法用（调用方退回"一个消息一个点"的老路）</returns>
   63:     public int Read(uint pointerId, double nowMs, ulong msgQpc)
   64:     {
   65:         Count = 0;
   66:         HistoryCount = 0;
   67:         MeanIntervalMs = 0;
   68:         Note = "";
   69: 
   70:         uint entries = MaxSamples;
   71:         if (!Native.GetPointerInfoHistory(pointerId, ref entries, _info))
   72:         {
   73:             Note = "GetPointerInfoHistory 失败 err=" + Marshal.GetLastWin32Error();
   74:             return 0;
   75:         }
   76: 
   77:         HistoryCount = (int)entries;
   78:         // 缓冲开小了会"成功但只给最近的几条"（官方语义），所以这里照 64 取，
   79:         // 并且把"系统其实给了更多"这件事留在 HistoryCount 里，供调用方判断合并率。
   80:         int n = (int)Math.Min(entries, (uint)MaxSamples);
   81:         if (n <= 0) { Note = "没有采样点"; return 0; }
   82:         if (entries > MaxSamples) Note = $"合并点被截断（系统报 {entries}，只取了 {MaxSamples}）";
   83: 
   84:         // 倒序 → 时间序：数组里 [0] 是最近的，我们要 [0] 是最早的。
   85:         for (int i = 0; i < n; i++)
   86:         {
   87:             ref readonly var src = ref _info[n - 1 - i];
   88:             ref var dst = ref _items[i];
   89: 
   90:             // D1 亚像素：鼠标/触摸多数不报 himetric，映射失败就退回整数像素。
   91:             int pixX = src.ptPixelLocationX;
   92:             int pixY = src.ptPixelLocationY;
   93:             if (!InputPrecision.TryMap(src.sourceDevice,
   94:                                        src.ptHimetricLocationX, src.ptHimetricLocationY,
   95:                                        pixX, pixY, out float mappedX, out float mappedY))
   96:             {
   97:                 mappedX = pixX;
   98:                 mappedY = pixY;
   99:             }
  100:             dst.X = mappedX;
  101:             dst.Y = mappedY;
  102:             dst.HasPressure = false;      // 非笔设备没有 penMask，也就没有压感
  103:             dst.Pressure = 0.5f;          // 占位中值（与 WPF 的无压感设备口径一致）
  104:             dst.InContact = (src.pointerFlags & Native.POINTER_FLAG_INCONTACT) != 0;
  105:             dst.TimeMs = nowMs;
  106:         }
  107: 
  108:         // 时间：尽量用每一点自带的时标算相对间隔，最新一点锚在 nowMs。
  109:         // 时标不可信时（合成输入、部分驱动）所有点用同一个时间——同一时刻的两个点
  110:         // 算不出速度，但**下一条消息的第一个点**与上一次之间仍有真实间隔，
  111:         // 所以预测器照样能拿到"帧与帧之间"的速度，只是精度差一些。
  112:         ulong newest = _info[0].PerformanceCount;
  113:         if (StampUsable(newest, msgQpc))
  114:         {
  115:             for (int i = 0; i < n; i++)
  116:             {
  117:                 ulong stamp = _info[n - 1 - i].PerformanceCount;
  118:                 _items[i].TimeMs = StampUsable(stamp, msgQpc)
  119:                     ? nowMs - Qpc.Ms(stamp, newest)
  120:                     : nowMs;
  121:             }
  122:             if (n > 1)
  123:             {
  124:                 double span = _items[n - 1].TimeMs - _items[0].TimeMs;
  125:                 MeanIntervalMs = span > 0 ? span / (n - 1) : 0;
  126:             }
  127:         }
  128:         else if (Note.Length == 0)
  129:         {
  130:             Note = "硬件时标不可用（间隔未知）";
  131:         }
  132: 
  133:         Count = n;
  134:         return n;
  135:     }
  136: 
  137:     /// <summary>
  138:     /// 和笔那条路（<see cref="PenSampleBuffer"/>）同一个口径：非零、不晚于收到时刻、
  139:     /// 且在 2 秒以内。合成输入上它可能是 0，直接减会得到荒谬的数。
  140:     /// </summary>
  141:     private static bool StampUsable(ulong stamp, ulong msgQpc)
  142:         => stamp != 0 && msgQpc != 0 && stamp <= msgQpc && (msgQpc - stamp) * Qpc.TicksToMs < 2000.0;
  143: }

================================================================
### P2.1 Feed point into predictor (AddPointCleaned) + CleanWindow pre-smoothing
FILE: src\InkEngine\Core\Engine.cs   lines 1360-1400 of 2881
================================================================
 1360:     {
 1361:         bool trail = WetMode == 1;
 1362:         OverlayWindow.InkTrailEnabled = trail;
 1363:         foreach (var w in _windows)
 1364:             if (!trail) w.EndInkTrail();
 1365:         _dirty = true;
 1366:     }
 1367: 
 1368:     /// <summary>`--clean N`：入笔前对位置与压力做 N 点滑动平均（0/1 = 关）。</summary>
 1369:     internal static int CleanWindow;
 1370: 
 1371:     private readonly System.Collections.Generic.List<(float X, float Y, float P)> _cleanBuf = new();
 1372: 
 1373:     /// <summary>
 1374:     /// 加一个点，必要时先净化。
 1375:     /// ⚠ 滞后 = 窗口内的点数（最多 N 个点）。N 别开太大：写到 5 就有点"笔尖拖着一截"了。
 1376:     /// </summary>
 1377:     private void AddPointCleaned(float x, float y, float p, double t)
 1378:     {
 1379:         if (ActiveStroke == null) return;
 1380:         InputBlackBox.Sample(t, x, y, p);   // 黑匣子：记录喂进预测器的原始点（回放靠它 1:1 复现）
 1381:         // 喂预测器。**用点自己的时间 `t`**（2026-10-16 修，用户同意）：
 1382:         //   · 笔/指针消息路径：`t` = 每点自带硬件时标（QPC）换算的相对时间——最新一点
 1383:         //     锚在 nowMs、批内其余点按真实间隔回推（见 PenSampleBuffer / PointerSampleBuffer）；
 1384:         //   · raw 补点 / 回放 / 合成输入：`t` 就是 NowMs（时标不可用时同样退化成 NowMs）。
 1385:         // 以前统一用 NowMs：**同一轮消息泵里收到的一批点会拿到同一个时间戳**（dt=0 被跳过），
 1386:         // 速度只能"跨批"估计——批内最后几步（往往正是拐弯那几笔）进不了速度，
 1387:         // 在批量投递的机器上就表现为"拐弯甩尾"。用 `t` 后批内间隔真实，方向立刻正确。
 1388:         // （两边的值在同一把引擎时钟上：t 是拿 NowMs 往回扣 QPC 差值，不是另一套时基。）
 1389:         if (PredictTailEnabled) _predictor.Add(x, y, t);
 1390:         if (CleanWindow <= 1) { ActiveStroke.AddPoint(x, y, p, t); return; }
 1391: 
 1392:         _cleanBuf.Add((x, y, p));
 1393:         if (_cleanBuf.Count > CleanWindow) _cleanBuf.RemoveAt(0);
 1394:         float ax = 0f, ay = 0f, ap = 0f;
 1395:         for (int i = 0; i < _cleanBuf.Count; i++)
 1396:         { ax += _cleanBuf[i].X; ay += _cleanBuf[i].Y; ap += _cleanBuf[i].P; }
 1397:         int n = _cleanBuf.Count;
 1398:         ActiveStroke.AddPoint(ax / n, ay / n, ap / n, t);
 1399:     }
 1400: 

================================================================
### P2.2 UpdatePredictTail: per-frame tail length governor, anchor, width
FILE: src\InkEngine\Core\Engine.cs   lines 1401-1545 of 2881
================================================================
 1401:     // ---- 自绘预测尾（2026-10-15 接入：线性预测，Chromium 同族）------------------
 1402:     // 旧账（"乱跳"的正身，写在 App.TailJumpTest 的注释里）：鼠标/兼容模式输入是突发的——
 1403:     // 来一阵 → 尾巴甩出去；间隔一超 40ms → 速度清零 → 尾巴整个消失。修法 = 长度限速平滑。
 1404:     // 纪律：只画显示（独立几何，不进文档/存档/命中）、每帧重建、慢写/反向/断笔由
 1405:     // InkPredictorLinear 内建把关；开关：设置「墨迹预测」行 / `--predict2`（**默认关**，2026-10-16 用户定）。
 1406:     // 2026-10-15 用户拍板：**取消毫秒调节**（「预测时长」行与 `--predlatency` 撤除）、
 1407:     // **替换 v6**（用户在 Win10 机器实测 v6 甩尾明显）——只剩这个线性预测 + 一个开关。
 1408:     // v6 备份 `.revert/2026-10-15-预测线性接入/`、说明 `记录归档/已停用-预测算法收口.md`、
 1409:     // 对照与 60Hz 结论见 `记录归档/调研-线性预测-Chromium.md`。
 1410:     internal static bool PredictTailEnabled;
 1411: 
 1412:     // 版本号显示见 Update.cs 末尾的 `ProductInfo`（界面工程用；它拿不到内部的 UpdateFeed）。
 1413:     // 唯一预测器（地平线固定 21.3ms = 实测端到端延迟；没有时长档）。
 1414:     private readonly InkPredictorLinear _predictor = new();
 1415:     // 预测点暂存（复用；**不是每帧 new**——v6 一次最多给 ≤6 个点，缓冲给足 64）。
 1416:     private readonly PredictedPoint[] _predBuf = new PredictedPoint[64];
 1417:     // 委托墨迹活跃时的预测缩放（2026-10-12 委托接入后）：湿墨已把"墨跟笔"做掉，
 1418:     // 预测应退场——默认缩到 0.35（留一丝对冲收笔交接）；`--wetpred 0` 全关 / `1` 回旧行为。
 1419:     private bool _trailActiveThisStroke;
 1420:     private float _wetPredScale = 0.35f;
 1421:     private float _tailLen;                               // 显示尾长（画布像素，限速平滑）
 1422:     private float _tailWidthState;                        // 尾宽平滑状态（0=未定）
 1423:     private readonly List<Vector2> _tailOffsets = new();  // 预测偏移（相对原始末点，画布坐标）
 1424:     private readonly List<Vector2> _tailCanvas = new();   // 供 Overlay：锚点 + 预测点（画布坐标）
 1425:     private float _tailWidth = 3f;
 1426: 
 1427:     /// <summary>Overlay 每帧读：预测尾现在该不该画（点数 ≥2 才画）。</summary>
 1428:     internal bool PredictTailActive =>
 1429:         PredictTailEnabled && ActiveStroke != null && _tailCanvas.Count >= 2;
 1430:     internal IReadOnlyList<Vector2> PredictTailPoints => _tailCanvas;
 1431:     internal float PredictTailWidth => _tailWidth;
 1432:     /// <summary>诊断（`--tailjumptest` / 黑匣子回放用）：喂点数 / 尾点数 / 当前尾长。</summary>
 1433:     internal string PredictTailDebug =>
 1434:         $"feed={_predictor.Count} canvas={_tailCanvas.Count} len={_tailLen:F1}";
 1435: 
 1436:     private void ResetPredictTail()
 1437:     {
 1438:         _predictor.Reset();
 1439:         _trailActiveThisStroke = false;
 1440:         _tailLen = 0f;
 1441:         _tailWidthState = 0f;
 1442:         _tailOffsets.Clear();
 1443:         _tailCanvas.Clear();
 1444:     }
 1445: 
 1446:     /// <summary>
 1447:     /// 每帧一次（渲染前）：算出这一帧要画多长的预测尾。
 1448:     /// **长度限速在"像素"上做**（治"跳跃的笔头"）：速度估计的帧间尖峰（批量投递、
 1449:     /// 压力变化）不再直接乘进偏移——尾巴长度按 伸展 ~2.2px/帧、回收 ~1.2px/帧
 1450:     /// （90Hz 下 ≈200/110 px/s）逼近目标，方向照旧。看得见的效果是"墨顺滑地跟上去/收回来"。
 1451:     /// （internal：自检的 `SettleFrames` 帧驱动器也要调它——它不走主循环。）
 1452:     /// </summary>
 1453:     internal void UpdatePredictTail()
 1454:     {
 1455:         _tailCanvas.Clear();
 1456:         if (!PredictTailEnabled || ActiveStroke == null || ActiveStroke.Points.Count < 2)
 1457:         {
 1458:             _tailLen = 0f;
 1459:             _tailOffsets.Clear();
 1460:             return;
 1461:         }
 1462: 
 1463:         float frameMs = _windows.Count > 0 && _windows[0].RefreshPeriodMs > 1.0
 1464:             ? (float)_windows[0].RefreshPeriodMs
 1465:             : 1000f / 90f;
 1466: 
 1467:         var pred = _predBuf;                      // 复用缓冲
 1468:         int n = _predictor.Predict(pred);         // 唯一预测器（2026-10-15 起：线性）
 1469:         if (n > 0)
 1470:         {
 1471:             var raw = ActiveStroke.Points[^1];
 1472:             _tailOffsets.Clear();
 1473:             for (int i = 0; i < n; i++)
 1474:                 _tailOffsets.Add(new Vector2(pred[i].X - raw.X, pred[i].Y - raw.Y));
 1475:             // 2026-10-12：本笔有系统委托轨迹（湿墨在画）→ 预测退场（×_wetPredScale）。
 1476:             if (_trailActiveThisStroke && _wetPredScale < 0.999f)
 1477:                 for (int i = 0; i < _tailOffsets.Count; i++)
 1478:                     _tailOffsets[i] = _tailOffsets[i] * _wetPredScale;
 1479:         }
 1480: 
 1481:         // ---- 长度限速（在"像素"上做，治"跳跃的笔头"）----
 1482:         // 速率按**时间**定义（px/ms）：60Hz 学校屏与 90Hz 本机观感不漂移（帧数不同、时间相同）。
 1483:         // 三段分开：正常伸出平滑 / 正常回缩短 / **预测失效时快收**——后者治
 1484:         // "急转处旧方向的尾留在屏幕上慢慢缩"（用户 2026-10-08 学校机："写快时急转偶尔跳一下"）。
 1485:         float tipLenRaw = 0f;
 1486:         if (n > 0 && _tailOffsets.Count > 0)
 1487:         {
 1488:             var o = _tailOffsets[^1];
 1489:             tipLenRaw = MathF.Sqrt(o.X * o.X + o.Y * o.Y);
 1490:         }
 1491:         // 2026-10-12：**DL 档的速度自适应限速**——快写时收放都要更快。
 1492:         // 离线对照（_ml-predict 总表 §八）：固定限速在快直线上吃掉 ~17px 滞后（13→30），
 1493:         // 自适应收回 ~80%（30→16.6）且乱甩仍跟得住。B4 档保持原常数（它当时是按原始
 1494:         // 突发输入调的，不动）。
 1495:         float extRate = 0.20f, retRate = 0.11f, fastRate = 0.72f;
 1496:         float rate = n <= 0
 1497:             ? fastRate * frameMs                                       // 失效：快收（≈8px/帧@90Hz）
 1498:             : (tipLenRaw > _tailLen ? extRate : retRate) * frameMs;    // 正常：伸 2.2 / 缩 1.2（@90Hz）
 1499:         _tailLen += Math.Clamp(tipLenRaw - _tailLen, -rate, rate);
 1500:         if (_tailLen < 0.4f) _tailLen = 0f;
 1501:         if (_tailLen <= 0f || _tailOffsets.Count == 0) return;
 1502: 
 1503:         // 锚点优先用"正在显示的平滑输出末点"（接头处连续，不会和笔身错开）；
 1504:         // 建模不成功（catmull/raw）时退回原始末点。
 1505:         Vector2 anchor;
 1506:         float anchorP = -1f;
 1507:         if (StrokeMotion.Build(ActiveStroke) && StrokeMotion.Count > 0)
 1508:         {
 1509:             var m = StrokeMotion.At(StrokeMotion.Count - 1);
 1510:             anchor = new Vector2(m.X, m.Y);
 1511:             anchorP = m.Z;
 1512:         }
 1513:         else
 1514:         {
 1515:             var r = ActiveStroke.Points[^1];
 1516:             anchor = new Vector2(r.X, r.Y);
 1517:         }
 1518: 
 1519:         // 尾宽：**与笔身末点同一来源**——压感取"建模输出末点"的压力，而不是原始末点
 1520:         //（原始压力可能是起笔那一下的尖峰，会让尾巴比笔身胖出一圈，看起来就是"笔头冒个圆"；
 1521:         // 2026-10-08 用户报的"起笔先出个圆"就是它＋短尾的观感）。宽度再做一阶平滑防闪。
 1522:         float pForWidth = anchorP >= 0f ? anchorP : ActiveStroke.Points[^1].P;
 1523:         float wTarget = ActiveStroke.HasPressure
 1524:             ? MathF.Max(1f, PressureWidth.HalfWidth(ActiveStroke.Width, pForWidth) * 2f)
 1525:             : MathF.Max(1f, ActiveStroke.Width);
 1526:         _tailWidthState = _tailWidthState <= 0f ? wTarget : _tailWidthState + (wTarget - _tailWidthState) * 0.3f;
 1527:         _tailWidth = _tailWidthState;
 1528: 
 1529:         // 太短的尾不画：圆端帽下"又短又粗"的一截看起来就是个圆点/圆头（同一条反馈）。
 1530:         if (_tailLen < 2f) return;
 1531: 
 1532:         var tipOff = _tailOffsets[^1];
 1533:         float tipOffLen = MathF.Max(1e-3f, MathF.Sqrt(tipOff.X * tipOff.X + tipOff.Y * tipOff.Y));
 1534:         float scale = _tailLen / tipOffLen;
 1535:         _tailCanvas.Add(anchor);
 1536:         for (int i = 0; i < _tailOffsets.Count; i++)
 1537:             _tailCanvas.Add(anchor + _tailOffsets[i] * scale);
 1538:     }
 1539: 
 1540: 
 1541:     /// <summary>录制缓冲：**识别器这一笔看到的那串点**（`TickDwellShape` 每次攒一份）。
 1542:     /// 只存引用、不复制 —— 没开录制时一个字节都不花。</summary>
 1543:     private Vector2[] _recordPts;
 1544: 
 1545:     /// <summary>这一笔认成了什么 / 为什么没认（写进录制文件的段头，方便按"失败的样本"归类）。</summary>

================================================================
### P2.3 Horizon auto-scaled by refresh rate (only place it is set)
FILE: src\InkEngine\Core\Engine.Host.cs   lines 1060-1092 of 2358
================================================================
 1060:             }
 1061:             s_map[w.Hwnd] = w;
 1062:             _windows.Add(w);
 1063:             Console.WriteLine($"overlay on monitor {hMon}: {r.Width}x{r.Height} at ({r.Left},{r.Top}) dpi={w.Dpi}");
 1064:             Console.WriteLine($"湿墨档位: {WetMode} {WetModeName(WetMode)}"
 1065:                               + "（设置里记着；Ctrl+Alt+Shift+W 循环切换，--wetmode 0..1 指定）");
 1066:             Console.WriteLine($"委托墨迹轨迹(InkTrail): {(OverlayWindow.InkTrailEnabled ? "开" : "关")}"
 1067:                               + $"（接口{OverlayWindow.InkTrailNote}）");
 1068:             Console.WriteLine($"湿墨呈现: {(OverlayWindow.SystemWetPreferred ? "系统轨迹独占（--syswet）" : "自己画（系统轨迹照喂）")}");
 1069:             // 调参时"我到底调上了没有"必须一眼看得见：这里印的是**生效值**，不是"可用/不可用"。
 1070:             // （2026-09-22 用户碰到的两个坑：--predictms 100 被静默夹到 15；--noinktrail 生效了没有
 1071:             //   只能靠猜。这两件事都不该靠猜。）
 1072:             // 2026-10-15：只剩线性预测（Chromium 同族）——算法行不再需要"档"的口径。
 1073:             // 2026-10-16：地平线**按刷新率缩放**（用户定：60Hz=10ms，其余按比例 600/Hz、收在 4~10ms）
 1074:             // ——取第一块屏（和显示层限速的帧预算同一个口径），放在下面这一行之前算好。
 1075:             if (_windows.Count == 1 && w.RefreshPeriodMs > 1.0)
 1076:                 _predictor.HorizonMs = Math.Clamp(0.6 * w.RefreshPeriodMs, 4.0, 10.0);
 1077:             Console.WriteLine(PredictTailEnabled
 1078:                 ? $"笔迹预测: 开（自绘尾；线性预测（Chromium 同族）；地平线 {_predictor.HorizonMs:F1} ms"
 1079:                   + $"（按 {(w.RefreshPeriodMs > 1.0 ? 1000.0 / w.RefreshPeriodMs : 60):F0}Hz 缩放）；"
 1080:                   + "设置「墨迹预测」可关 / --nopredict2）"
 1081:                 : "笔迹预测: 关（设置 → 书写 → 墨迹预测；--predict2 可再开）");
 1082:             // 书写期间的 GC 低延迟档：低配上"偶发卡一下"的第一嫌疑就是它没生效。
 1083:             // 这里印的是**读回来的实际状态**（见 GcLatency.Describe），不是"我们想让它开"。
 1084:             Console.WriteLine($"书写期间 GC 低延迟档: {GcLatency.Describe()}"
 1085:                               + $"（SustainedLowLatency，最后一笔后 {GcLatency.HoldMs / 1000:F0} 秒退回）");
 1086: 
 1087:             // 系统笔设置：**"长按当右键"最容易在板书时添乱**——笔尖停住不动会被判成长按，
 1088:             // 而板书时停顿是常态。这里只**如实打印读到的数值**，不解释哪个取值代表开还是关
 1089:             //（那套取值我们没有可靠出处，不能猜；本项目的规矩是不许把猜的写成结论）。
 1090:             // 想改就去：设置 → 蓝牙和设备 → 笔和 Windows Ink → 其他笔设置。
 1091:             {
 1092:                 const string penKey = @"Software\Microsoft\Wisp\Pen\SysEventParameters";

================================================================
### P2.4 Predict switch and CLI entry points
FILE: src\InkEngine\Core\Engine.Host.cs   lines 380-402 of 2358
================================================================
  380:             var motionMode = StrokeMotionMode.Mean2;   // 2026-10-04 默认档（用户定稿）
  381:             // **过点曲线化总开关**（`--smooth` / `--nosmooth`）：2026-10-06 接回来的。
  382:             // 它之前被注释掉、而 `StrokeMotion.SetMode` 又把它按模式强制关掉，
  383:             // 结果是"文档说默认开、`--nosmooth` 是对照开关"，实际**永远关着**：
  384:             // `--nosmooth` 没有任何效果，`--smoothshow` 出的 off/on 两张图逐像素相同
  385:             // （实测：不同点数 = 0）。现在它只管它该管的——曲线化开不开。
  386:             if (args.Contains("--nosmooth")) StrokeSmoothing.SetEnabled(false);
  387:             if (args.Contains("--smooth")) StrokeSmoothing.SetEnabled(true);
  388:             // 自绘预测尾（2026-10-08 用户 90Hz 真机验收 → 2026-10-09 改默认关 →
  389:             // 2026-10-14 发布测试版起默认开 → **2026-10-16 用户定：以后默认关**）。
  390:             // 2026-10-15：接入线性预测（Chromium 同族）、v6 退役（见 `记录归档/已停用-预测算法收口.md`）。
  391:             // 设置页「墨迹预测」开关，偏好落盘 `ui.predict2`（**默认关，只写"开过"的那一份**）；
  392:             // `--nopredict2` 强关、`--predict2` 强开，两者都给对照实验用、优先于偏好。
  393:             // **时长不可调**（用户定）：地平线按刷新率自动缩放，见 InkPredictorLinear。
  394:             _noPredictArg = args.Contains("--nopredict2");
  395:             _forcePredictArg = args.Contains("--predict2");
  396:             for (int i = 0; i < args.Length - 1; i++)
  397:                 if (args[i] == "--wetpred" && float.TryParse(args[i + 1], out float wp))
  398:                     _wetPredScale = Math.Clamp(wp, 0f, 1f);
  399:             ApplyPredictTailSetting();
  400:             // 光标风格（2026-10-16 用户拍板：**三支笔统一系统斜笔＝默认**）：
  401:             // `--nosyscursor` 退回"自绘落点"（笔尖环 / 圆盘 / 实心点）做对照；
  402:             // `--syscursor` 是默认行为，保留写法（写不写一样）。

================================================================
### P3 THE predictor: first-order linear + arc-length cap + direction gate
FILE: src\InkEngine\Prediction\InkPredictorLinear.cs   lines 1-273 of 273
================================================================
    1: // ============================================================================
    2: //  InkPredictorLinear.cs —— 线性预测（Chromium 同族）+ 弧长安全层
    3: //                            **唯一预测器**（2026-10-15 接入，替换 v6）
    4: //
    5: //  来源：用户 2026-10-15 提供的 `线性预测-Chromium.zip`（LinearPredictor.cs）。
    6: //  对照 Chromium 源码：ui/base/prediction/linear_predictor.cc（BSD-3）
    7: //      p(t) = p0 + v·t + ½·a·t²
    8: //  其中 v 由最近两点算，a 由最近两个速度算——都用喂进来那串点自己的时标。
    9: //
   10: //  与 Chromium 原式的差异（交付件里带消融实测，2026-10-15 照抄结论）：
   11: //    · **默认一阶（UseAcceleration=false）**：二阶的 a 由速度差分得到、噪声极大，
   12: //      离线 A/B（625 条轨迹）里"一阶·无限幅"延迟消除率 58.8%、横向偏离最大 53.84、
   13: //      闪烁 4.22；"二阶·无限幅"只剩 8.7% 消除率、偏离最大 153.35、闪烁 11.74。
   14: //      Chromium 能用二阶是因为它前面还有一层 one-euro filter 做平滑；我们没有那层。
   15: //    · **弧长安全层**（ArcCap=6 + 方向自适应 DirAdaptive=4/DirFloor=0）：
   16: //      实测（625 条轨迹，L=21.3ms）vs v6——消除率 42.0 vs 41.9 持平，感知滞后 p95
   17: //      22.66 vs 23.36、偏离 p95 1.59 vs 2.25、可见甩尾率 0.04% vs 0.13%、方向夹角 95
   18: //      32.2° vs 56.8° 全面更好；最坏偏离两边同为 6px 硬保证（弧长截断的功劳）。
   19: //      结论在 L=15/21.3/30/60ms 四个延迟档全部成立。
   20: //      ⇒「一阶核心 + 弧长截断 + 方向自适应门控」用约 1/5 的代码量胜过 v6。
   21: //  想恢复纯 Chromium 行为：ArcCap = 0。想更跟手（接受 12px 最坏）：
   22: //  ArcCap = 8, DirAdaptive = 2, DirFloor = 2。
   23: //
   24: //  【2026-10-15 用户定的接入口径（2026-10-16 修订）】
   25: //    · **只保留预测开关**：设置「墨迹预测」一行（+ `--predict2/--nopredict2` 对照）。
   26: //      **取消毫秒调节**——「预测时长」设置行与 `--predlatency` 一并撤除。
   27: //    · 替换 v6：V6 源码备份 `.revert/2026-10-15-预测线性接入/`，说明见
   28: //      `记录归档/已停用-预测算法收口.md`；对照与 60Hz 结论见
   29: //      `记录归档/调研-线性预测-Chromium.md`。
   30: //    · **2026-10-16 修订**：地平线改为**按刷新率自动缩放**（引擎在窗口建好后设定，
   31: //      60Hz=10ms、其余按 600/Hz 收在 4~10ms——用户口径"宁可少补、不要多补"）；
   32: //      本类的 21.3 只是未经缩放时的出厂参考值。喂点时间戳同时改为**用点自己的硬件时标**
   33: //      （见 Engine.AddPointCleaned）。
   34: //
   35: //  零依赖 · 无反射 · Native AOT 直接编译 · 时间毫秒 / 长度像素
   36: // ============================================================================
   37: namespace InkEngine;
   38: 
   39: /// <summary>预测出来的一个未来点（屏幕坐标 + 它对应的时间）。
   40: /// （v6 退役后本结构随唯一预测器落在这里。）</summary>
   41: internal struct PredictedPoint
   42: {
   43:     public float X, Y;
   44:     public double TimeMs;
   45: }
   46: 
   47: /// <summary>
   48: /// 线性预测器（唯一实现，2026-10-15 起）。喂点 → 每帧 <see cref="Predict"/> 取
   49: /// 一串未来点，交给显示层限速后画成"预测尾"。
   50: ///
   51: /// 纪律（和 v6 相同——这一层没变）：只算显示用的偏移，不进文档/存档/命中；
   52: /// 抬笔、换笔、换档都会 <see cref="Reset"/>。
   53: /// </summary>
   54: internal sealed class InkPredictorLinear
   55: {
   56:     // ---- 可调参数（产品里不再暴露给设置/命令行；离线评测工具会用）----
   57: 
   58:     /// <summary>
   59:     /// 预测地平线（毫秒）。**由引擎按刷新率自动缩放**（2026-10-16 用户定）：
   60:     /// 窗口建好后设为 `clamp(0.6 × 帧周期ms, 4, 10)`——60Hz=10ms、90Hz≈6.7ms、120Hz=5ms；
   61:     /// 取舍口径："宁可少补一点（更不甩），不要多补"。
   62:     /// 这里的 21.3 只是**未经缩放时的出厂参考值**（= 曾经的实测端到端延迟 21.3ms）。
   63:     /// 产品里没有毫秒入口；只有离线评测（`--pdmetrics`）按语料 dt 临时覆盖。
   64:     /// </summary>
   65:     public double HorizonMs = 21.3;
   66:     /// <summary>
   67:     /// true = 二阶（含 ½at²，Chromium 原式）；false = 一阶（纯线性 p0+vt）。
   68:     /// **默认 false（一阶）**——A/B 实测一阶明显更好（见文件头）；想回 Chromium 原式设 true。
   69:     /// </summary>
   70:     public bool UseAcceleration = false;
   71:     /// <summary>一次最多几个预测点。</summary>
   72:     public int MaxPoints = 8;
   73:     /// <summary>
   74:     /// 固定限幅（px）：每个预测点沿「笔尖→该点」射线压到半径内（**径向**限幅）。
   75:     /// 12 = 交付件默认（配合下面的弧长截断，实际外沿由 ArcCap 决定）。
   76:     /// </summary>
   77:     public double MaxDistance = 12.0;
   78:     /// <summary>
   79:     /// 【安全层 · 弧长截断（px），0 = 关闭】默认 6——**这是"最坏偏离 6px 硬保证"的来源**。
   80:     ///
   81:     /// 与 <see cref="MaxDistance"/> 的区别：
   82:     ///   · MaxDistance 是**径向**限幅——会改变预测形状（直线时点塌缩、弧线被拉扁）；
   83:     ///   · ArcCap 是**弧长**截断——从笔尖起沿预测折线累积长度，超过 cap 就在该段内
   84:     ///     线性插值切断并停止。**保留预测的形状**，只砍总长度。
   85:     /// </summary>
   86:     public double ArcCap = 6.0;
   87:     /// <summary>
   88:     /// 【安全层 · 方向自适应强度，0 = 关闭】默认 4。
   89:     /// 用「最近几段行进方向的平均变化（弧度/段）」衡量运动不平稳度，
   90:     /// 方向越乱，预测尾越短：cap_eff = ArcCap × max(DirFloor, 1 − da×(inst − DirThresh))。
   91:     /// </summary>
   92:     public float DirAdaptive = 4.0f;
   93:     /// <summary>方向不稳度起算阈值（弧度/段）。低于它完全不收缩，正常书写不受影响。</summary>
   94:     public float DirThresh = 0.35f;
   95:     /// <summary>
   96:     /// 方向自适应收缩下限。**0 = 门控**：方向极度不稳时这一帧直接不预测
   97:     /// （A/B：只有下限为 0 才真正改善夹角；0.5/1.0 与关闭无区别）。
   98:     /// </summary>
   99:     public float DirFloor = 0f;
  100:     /// <summary>方向不稳度 EMA 的平滑系数。越大反应越快。</summary>
  101:     public float DirEmaA = 0.3f;
  102:     /// <summary>低于这个速度（px/ms）不预测（0 = 不设门槛）。</summary>
  103:     public float MinSpeed = 0.0f;
  104:     /// <summary>相邻采样间隔超过这个值（ms）就当断笔（同 v6 的 40ms 口径）。</summary>
  105:     public double MaxGapMs = 40.0;
  106: 
  107:     // ---- 状态 ----
  108:     private float _x1, _y1, _x2, _y2;
  109:     private double _t1, _t2;
  110:     private float _vx, _vy;          // 最近一次速度（px/ms）
  111:     private float _pvx, _pvy;        // 上一次速度（算加速度）
  112:     private float _ax, _ay;          // 加速度（px/ms²）
  113:     private bool _hasV, _hasA;
  114:     private int _count;
  115:     private readonly double[] _taus = new double[16];
  116:     // 方向不稳度：最近 4 段方向 + 相邻夹角 EMA
  117:     private readonly float[] _dirX = new float[4];
  118:     private readonly float[] _dirY = new float[4];
  119:     private int _dirN;
  120:     private float _dirEma;
  121: 
  122:     public float TipX => _x2;
  123:     public float TipY => _y2;
  124:     public float Speed => MathF.Sqrt(_vx * _vx + _vy * _vy);
  125:     /// <summary>当前累积的采样点数（诊断用；v6 的 Count 同一口径）。</summary>
  126:     public int Count => _count;
  127:     /// <summary>当前方向不稳度 EMA（诊断用，0 = 平稳）。</summary>
  128:     public float DirEma => _dirEma;
  129: 
  130:     public void Reset()
  131:     {
  132:         _count = 0;
  133:         _vx = _vy = _pvx = _pvy = _ax = _ay = 0f;
  134:         _hasV = _hasA = false;
  135:         _dirN = 0;
  136:         _dirEma = 0f;
  137:     }
  138: 
  139:     /// <summary>喂一个采样点（屏幕坐标 + 它自己的时标）。</summary>
  140:     public void Add(float x, float y, double timeMs)
  141:     {
  142:         if (_count > 0 && (timeMs - _t2) > MaxGapMs)
  143:             Reset();                       // 断笔：间隔太大，重新起一条轨迹
  144: 
  145:         _x1 = _x2; _y1 = _y2; _t1 = _t2;
  146:         _x2 = x; _y2 = y; _t2 = timeMs;
  147:         if (_count < 3) _count++;
  148: 
  149:         if (_count < 2) return;
  150:         float dt = (float)(_t2 - _t1);
  151:         if (dt <= 0f) return;
  152: 
  153:         _pvx = _vx; _pvy = _vy;
  154:         _vx = (_x2 - _x1) / dt;
  155:         _vy = (_y2 - _y1) / dt;
  156: 
  157:         if (_hasV)
  158:         {
  159:             _ax = (_vx - _pvx) / dt;
  160:             _ay = (_vy - _pvy) / dt;
  161:             _hasA = true;
  162:         }
  163:         _hasV = true;
  164: 
  165:         // ---- 方向不稳度：维护最近 4 段方向，相邻夹角做 EMA ----
  166:         float ddx = _x2 - _x1, ddy = _y2 - _y1;
  167:         float dn = MathF.Sqrt(ddx * ddx + ddy * ddy);
  168:         if (dn > 1e-9f)
  169:         {
  170:             ddx /= dn; ddy /= dn;
  171:             if (_dirN > 0)
  172:             {
  173:                 // 与上一段比较
  174:                 float px_ = _dirX[(_dirN - 1) % 4], py_ = _dirY[(_dirN - 1) % 4];
  175:                 float c = ddx * px_ + ddy * py_;
  176:                 c = c < -1f ? -1f : (c > 1f ? 1f : c);
  177:                 float ang = MathF.Acos(c);
  178:                 _dirEma = _dirEma + DirEmaA * (ang - _dirEma);
  179:             }
  180:             _dirX[_dirN % 4] = ddx;
  181:             _dirY[_dirN % 4] = ddy;
  182:             _dirN++;
  183:         }
  184:     }
  185: 
  186:     /// <summary>
  187:     /// 生成预测点（时间序，全部在最后一点之后）。
  188:     /// </summary>
  189:     /// <returns>写进 <paramref name="buf"/> 的个数；0 = 不预测</returns>
  190:     public int Predict(PredictedPoint[] buf)
  191:     {
  192:         if (_count < 2 || buf == null || buf.Length == 0) return 0;
  193:         if (MinSpeed > 0f && Speed < MinSpeed) return 0;
  194: 
  195:         // 采样间隔：优先用真实间隔（注：这是交付件的原口径，与 v6 的取法略有差别，
  196:         // A/B 数据就是在这份代码上测的——不"顺手修"）。
  197:         double interval = 0;
  198:         if (_count >= 2)
  199:         {
  200:             double span = (_t2 - (_count >= 3 ? _t1 : _t2)) / (_count >= 3 ? 2 : 1);
  201:             if (span > 0.1 && span <= MaxGapMs) interval = span;
  202:         }
  203:         if (interval <= 0) interval = 8.0;
  204: 
  205:         double horizon = HorizonMs;
  206:         int cap = Math.Min(Math.Min(MaxPoints, buf.Length), _taus.Length);
  207:         int steps = Math.Max(0, (int)Math.Floor(horizon / interval));
  208:         if (steps > cap) steps = cap;
  209: 
  210:         int n = 0;
  211:         for (int i = 1; i <= steps; i++) _taus[n++] = interval * i;
  212:         if (n == 0 || horizon - _taus[n - 1] > 1e-6)
  213:         {
  214:             if (n < cap) _taus[n++] = horizon;
  215:             else if (n > 0) _taus[n - 1] = horizon;
  216:         }
  217: 
  218:         for (int i = 0; i < n; i++)
  219:         {
  220:             float t = (float)_taus[i];
  221:             float dx = _vx * t;
  222:             float dy = _vy * t;
  223:             if (UseAcceleration && _hasA)
  224:             {
  225:                 dx += 0.5f * _ax * t * t;
  226:                 dy += 0.5f * _ay * t * t;
  227:             }
  228:             float len = MathF.Sqrt(dx * dx + dy * dy);
  229:             if (len > MaxDistance && len > 1e-9f)
  230:             {
  231:                 float k = (float)MaxDistance / len;
  232:                 dx *= k; dy *= k;
  233:             }
  234:             buf[i] = new PredictedPoint
  235:             {
  236:                 X = _x2 + dx,
  237:                 Y = _y2 + dy,
  238:                 TimeMs = _t2 + _taus[i],
  239:             };
  240:         }
  241: 
  242:         // ---- 安全层：方向自适应 + 弧长截断 ----
  243:         if (ArcCap > 0.0)
  244:         {
  245:             double arcCap = ArcCap;
  246:             if (DirAdaptive > 0f && _dirEma > DirThresh)
  247:                 arcCap = ArcCap * Math.Max(DirFloor, 1.0 - DirAdaptive * (_dirEma - DirThresh));
  248:             if (arcCap <= 0.0)
  249:                 return 0;                       // 门控：方向极度不稳，本帧不预测
  250: 
  251:             double acc = 0.0, cx = _x2, cy = _y2;
  252:             int keep = 0;
  253:             for (int i = 0; i < n; i++)
  254:             {
  255:                 double qx = buf[i].X, qy = buf[i].Y;
  256:                 double seg = Math.Sqrt((qx - cx) * (qx - cx) + (qy - cy) * (qy - cy));
  257:                 if (acc + seg >= arcCap && seg > 1e-9)
  258:                 {
  259:                     double u = Math.Max(0.0, (arcCap - acc) / seg);
  260:                     buf[i].X = (float)(cx + (qx - cx) * u);
  261:                     buf[i].Y = (float)(cy + (qy - cy) * u);
  262:                     keep = i + 1;
  263:                     break;
  264:                 }
  265:                 acc += seg;
  266:                 cx = qx; cy = qy;
  267:                 keep = i + 1;
  268:             }
  269:             n = keep;
  270:         }
  271:         return n;
  272:     }
  273: }

================================================================
### P4.1 Smoothing layer: modes and parameters
FILE: src\InkEngine\Input\StrokeMotion.cs   lines 1-120 of 837
================================================================
    1: // [职责] 笔迹运动模型对照台（M0–M7）。
    2: // [测试] --motiontest
    3: 
    4: using System.Numerics;
    5: using System.Runtime.CompilerServices;
    6: 
    7: namespace InkEngine;
    8: 
    9: /// <summary>
   10: /// **笔迹运动模型对照台**（2026-10-03，第一轮"细笔抖动到底归谁"实验的总开关）。
   11: ///
   12: /// 八个模式，一个模式一个来源，不许混合（用户定的移植纪律）：
   13: ///   · <see cref="StrokeMotionMode.Raw"/>     M0：什么都不做（现状 `--nosmooth` 的观感）
   14: ///   · <see cref="StrokeMotionMode.Catmull"/> M1：现状——过点 centripetal Catmull-Rom + 角点保护
   15: ///   · <see cref="StrokeMotionMode.Sliding"/> M2：google/ink 滑动时间窗（1:1，见 GoogleInkSlidingWindow.cs）
   16: ///   · <see cref="StrokeMotionMode.Spring"/>  M3：google/ink-stroke-modeler 弹簧模型（1:1，见 InkModel.cs）
   17: ///   · <see cref="StrokeMotionMode.OneEuro"/> M4：1€ 滤波（Casiez 2012，速度自适应低通）
   18: ///   · <see cref="StrokeMotionMode.Mean"/>    M5：固定窗口算术平均（Xournal++/GIMP 那条思路，自实现）
   19: ///   · <see cref="StrokeMotionMode.Mean2"/>   M6：距离窗平均 ＋ 过点曲线 ＋ 收笔追赶（2026-10-04 定稿默认）
   20: ///   · <see cref="StrokeMotionMode.Gauss"/>   M7：Xournal++ VelocityGaussian 速度高斯权重平均
   21: ///        ＋收笔二次样条（GPL 上游，只按行为自实现，见 BuildGauss；2026-10-04）
   22: ///
   23: /// 渲染期加工，不落盘；M2/M3/M4/M5 活笔也生效（各自结果只增/尾部可改，见各实现注释）。
   24: /// 静态复用输出缓冲（x, y, 压力）——和 <see cref="StrokeSmoothing"/> 同一个理由。
   25: /// </summary>
   26: internal enum StrokeMotionMode
   27: {
   28:     Raw = 0,
   29:     Catmull = 1,
   30:     Sliding = 2,
   31:     Spring = 3,
   32:     OneEuro = 4,
   33:     Mean = 5,
   34:     /// <summary>M5+：距离窗平均 ＋ 过点曲线（角点保护）＋ 收笔追赶（2026-10-04）。</summary>
   35:     Mean2 = 6,
   36:     /// <summary>M7：Xournal++ VelocityGaussian 速度高斯权重平均 ＋ 收笔二次样条（2026-10-04，按行为自实现）。</summary>
   37:     Gauss = 7,
   38: }
   39: 
   40: internal static class StrokeMotion
   41: {
   42:     /// <summary>
   43:     /// 默认档 = **mean2**（2026-10-04 用户拍板定稿）：距离窗 + 过点曲线 + 收笔追赶。
   44:     /// 其余模式全部保留（`--motion <名字>` 切换，做对照）。
   45:     /// </summary>
   46:     public static StrokeMotionMode Mode = StrokeMotionMode.Mean2;
   47: 
   48:     /// <summary>模式/参数版本：几何缓存必须算进缓存键。</summary>
   49:     public static int Version { get; private set; }
   50: 
   51:     public static void SetMode(StrokeMotionMode mode)
   52:     {
   53:         if (Mode != mode)
   54:         {
   55:             Mode = mode;
   56:             Version++;
   57:         }
   58:         // [2026-10-06 修正] 这里原来有一句
   59:         //     StrokeSmoothing.SetEnabled(mode == StrokeMotionMode.Catmull);
   60:         // 理由写的是"避免两条曲线叠加"。但它有两个问题：
   61:         //
   62:         //  ① **和文档矛盾**：StrokeSmoothing 的文件头与 Engine.Run 的注释都写着
   63:         //     "默认开（2026-09-28 用户拍板：默认开也没关系）"；这一句让默认档
   64:         //     （mean2）下 Enabled 恒为 false，等于把"默认开"变成"永远关"。
   65:         //  ② **它管的那条路根本没有"第二条曲线"**：Enabled 只被
   66:         //     `BuildCenterlineCore` / `BuildPressureSegments` 的**非模型路径**读
   67:         //     （被橡皮擦过的笔、回放前缀、建模失败的笔）。那条路没有模型输出，
   68:         //     也就无所谓叠加——把它关掉的结果是**这些笔直接退化成折线**。
   69:         //
   70:         // 所以：Enabled 现在只由 `--nosmooth` / `--smooth` 控制（见 Engine.Run），
   71:         // 不再跟着运动模式走。
   72:     }
   73: 
   74:     public static void BumpVersion() => Version++;
   75: 
   76:     // ---- 参数（命令行可调；默认值分别来自各自上游/文献）----------------------
   77:     /// <summary>M2 滑动窗时长（秒）。google/ink 默认 20ms。</summary>
   78:     public static double SlidingWindowSeconds = 0.020;
   79:     /// <summary>M4 1€ 滤波：最小截止频率（Hz）。Casiez 参考默认 1.0。</summary>
   80:     public static double OneEuroMinCutoff = 1.0;
   81:     /// <summary>M4 1€ 滤波：速度系数。参考默认 0.007（配合 120Hz 量级）。</summary>
   82:     public static double OneEuroBeta = 0.007;
   83:     /// <summary>M4 1€ 滤波：速度信号的截止频率（Hz）。参考默认 1.0。</summary>
   84:     public static double OneEuroDerivativeCutoff = 1.0;
   85:     /// <summary>M5 均值窗：取最近几个采样点求平均（Xournal++ 的 buffersize）。</summary>
   86:     public static int MeanWindow = 4;
   87:     /// <summary>
   88:     /// M5+（mean2）距离窗：只平均"最近这么长一段路径"内的点（画布像素）。
   89:     /// 好处：滞后不再随速度线性增长，而是恒定在约半个窗口；采样率高低也不影响手感。
   90:     /// 默认 12 画布像素（200% 屏上约 6 逻辑像素）——比 20 更跟手，慢写仍有足够多的点可平均。
   91:     /// </summary>
   92:     public static float Mean2WindowPx = 12f;
   93:     // ---- M6g（2026-10-08 新增）：高斯权 + 速度自适应 σ ------------------------
   94:     // 用户硬要求：**正常书写速度下墨不许落在笔尖后面（不许有可见的"固定距离"）**，
   95:     // 同时慢写/细字保留去抖。均匀窗的滞后恒为窗长一半（12px 窗 ≈ 6px）；把窗内权重
   96:     // 改成"到笔尖的路径距离做高斯"后，质心滞后 ≈ 0.8σ（同样平滑跨度下约为均匀窗一半），
   97:     // σ 再随速度收缩，快写进一步贴笔。**默认开**（2026-10-08 真机验收：亚像素 + σ3.0→1.2）；
   98:     // 退回旧行为用 `--mean2guniform`（均匀窗），或 `--mean2gsigma/--mean2gfast` 调 σ。
   99:     public static bool Mean2Gauss = true;
  100:     /// <summary>慢速 σ（画布像素）。默认 3.0（2026-10-08 用户真机验收"跟手且不抖"）。</summary>
  101:     public static float Mean2SigmaSlow = 3f;
  102:     /// <summary>快速 σ（画布像素）。</summary>
  103:     public static float Mean2SigmaFast = 1.2f;
  104:     /// <summary>速度分界（px/ms）：≤ Slow 用 σSlow；≥ Fast 用 σFast；中间线性。</summary>
  105:     public static float Mean2SpeedSlow = 0.4f;
  106:     public static float Mean2SpeedFast = 1.6f;
  107:     /// <summary>笔尖混合上限（0~0.6）：out=(1−λ)·高斯均+λ·原始末点；λ 随速度升到它。默认 0=不混。</summary>
  108:     public static float Mean2TipBlendMax;
  109:     /// <summary>M7 Gauss：Xournal++ `stabilizerSigma` 默认 0.5（行为口径，见 StrokeStabilizer.cpp）。</summary>
  110:     public static double GaussSigma = 0.5;
  111:     /// <summary>M7 Gauss：收笔二次样条，对应 Xournal++ `stabilizerFinalizeStroke`（默认 true）。</summary>
  112:     public static bool GaussFinalize = true;
  113:     // [删除 2026-10-05] `Mean2CurveKind/Mean2CurveMode/CurveModeled`（曲线档选择）、
  114:     // `Mean2TipOverlay`（原始点笔尖叠加）、`PredictTip`（预测笔尖叠加）：随停用/删除清理。
  115:     // mean2 的曲线层固定为过点曲线；恢复见 `已停用-渲染实验.md` + `.revert/`。
  116: 
  117:     // ---- 静态复用输出缓冲 -------------------------------------------------
  118:     private static Vector3[] _buffer = new Vector3[1024];
  119:     public static int Count { get; private set; }
  120:     public static Vector3 At(int i) => _buffer[i];

================================================================
### P4.2 mean2: distance window + gaussian weights + speed-adaptive sigma + tail catch-up
FILE: src\InkEngine\Input\StrokeMotion.cs   lines 384-560 of 837
================================================================
  384:     // ---- M5+（mean2）：距离窗平均 + 收笔追赶 ---------------------------------
  385: 
  386:     /// <summary>
  387:     /// 距离窗：只保留"最近 <see cref="Mean2WindowPx"/> 像素路径"内的点再取平均。
  388:     ///   · 慢写：窗内点很多 → 强平滑（和 M5 一样甚至更强）；
  389:     ///   · 快写：窗内点少 → 滞后被钳在"半个窗口"，不随速度线性增长；
  390:     ///   · 采样率变化（Windows Ink 开/关）不再改变手感。
  391:     /// 落笔后（!RawWhileLive）追加"半程点 + 真实末点"两步收笔追赶，末端不再短一截。
  392:     /// </summary>
  393:     private static bool BuildMean2(Stroke s, MotionCache cache)
  394:     {
  395:         var pts = s.Points;
  396:         // M6g：高斯权的权尾在 3σ 处已 <0.01；窗裁到 max(原窗, 3σSlow+1) 就够。
  397:         float trimPx = Mean2Gauss ? MathF.Max(Mean2WindowPx, 3f * Mean2SigmaSlow + 1f) : Mean2WindowPx;
  398:         for (int i = cache.Mean2Fed; i < pts.Count; i++)
  399:         {
  400:             var p = new Vector3(pts[i].X, pts[i].Y, s.HasPressure ? pts[i].P : 0.5f);
  401:             float d = cache.Mean2Points.Count == 0
  402:                 ? 0f
  403:                 : Vector2.Distance(
  404:                     new Vector2(cache.Mean2Points[^1].X, cache.Mean2Points[^1].Y),
  405:                     new Vector2(p.X, p.Y));
  406:             cache.Mean2Points.Add(p);
  407:             cache.Mean2Cum.Add((cache.Mean2Cum.Count == 0 ? 0f : cache.Mean2Cum[^1]) + d);
  408:             cache.Mean2Times.Add(cache.Times != null && i < cache.Times.Length ? cache.Times[i] : 0.0);
  409: 
  410:             // 从窗口头部裁掉超出距离的点（至少留最后一个）。
  411:             float tail = cache.Mean2Cum[^1];
  412:             int keep = 0;
  413:             while (keep + 1 < cache.Mean2Cum.Count && tail - cache.Mean2Cum[keep] > trimPx)
  414:                 keep++;
  415:             if (keep > 0)
  416:             {
  417:                 cache.Mean2Points.RemoveRange(0, keep);
  418:                 cache.Mean2Cum.RemoveRange(0, keep);
  419:                 cache.Mean2Times.RemoveRange(0, keep);
  420:             }
  421: 
  422:             if (!Mean2Gauss)
  423:             {
  424:                 Vector3 sum = Vector3.Zero;
  425:                 foreach (var v in cache.Mean2Points) sum += v;
  426:                 cache.Out.Add(sum / cache.Mean2Points.Count);
  427:             }
  428:             else
  429:             {
  430:                 cache.Out.Add(Mean2GaussWeighted(cache));
  431:             }
  432:         }
  433:         cache.Mean2Fed = pts.Count;
  434:         if (pts.Count > 0) cache.LastFedTime = cache.Times[pts.Count - 1];
  435:         cache.Mean2BaseCount = cache.Out.Count;
  436: 
  437:         // 收笔追赶：抬笔那一下把滞后补回真实末点（半程 + 末点两步，避免硬折）。
  438:         if (!s.RawWhileLive && !cache.Mean2Ended && cache.Out.Count > 0)
  439:         {
  440:             var lastRaw = new Vector3(pts[^1].X, pts[^1].Y, s.HasPressure ? pts[^1].P : 0.5f);
  441:             var lastOut = cache.Out[^1];
  442:             if (Vector2.Distance(new Vector2(lastOut.X, lastOut.Y),
  443:                                  new Vector2(lastRaw.X, lastRaw.Y)) > 1f)
  444:                 cache.Out.Add((lastOut + lastRaw) * 0.5f);
  445:             cache.Out.Add(lastRaw);
  446:             cache.Mean2Ended = true;
  447:         }
  448: 
  449:         // [删除 2026-10-05] 活笔笔尖叠加（`--predicttip` / `--mean2tip`）：随停用/删除清理。
  450:         return cache.Out.Count >= 2;
  451:     }
  452: 
  453:     /// <summary>
  454:     /// M6g：窗内"高斯权 + 速度自适应 σ + 可选笔尖混合"的平均（2026-10-08）。
  455:     ///   · 权 w = exp(−(d/σ)²/2)，d = 沿路径到笔尖的距离（笔尖 = 0）——越靠笔尖权越大，
  456:     ///     质心滞后 ≈ 0.8σ；同样 σ 下的"平滑跨度"仍有 2.5σ 量级；
  457:     ///   · σ 按最近一段的实测速度在 [σFast..σSlow] 线性取值，并对 σ 与 λ 做一阶平滑
  458:     ///     （0.25/点），防输出"忽松忽紧"地脉动；
  459:     ///   · 可选 λ（默认 0）：out = (1−λ)·高斯均 + λ·原始末点，λ 随速度升到 TipBlendMax。
  460:     /// d 用**路径距离**（不是欧氏），所以和均匀窗一样"贴着路径走"——圆弧不切角、形状不丢。
  461:     /// </summary>
  462:     private static Vector3 Mean2GaussWeighted(MotionCache cache)
  463:     {
  464:         var pts = cache.Mean2Points;
  465:         var cum = cache.Mean2Cum;
  466:         var times = cache.Mean2Times;
  467:         int n = pts.Count;
  468:         if (n == 1) return pts[0];
  469: 
  470:         // ---- 速度：最近 ~6 点的路径速度（px/ms）→ σ、λ 的目标值 ----
  471:         float v = float.NaN;
  472:         if (times.Count == n)
  473:         {
  474:             int j = Math.Max(0, n - 6);
  475:             double dtMs = (times[^1] - times[j]) * 1000.0;
  476:             if (dtMs > 0.05) v = (float)((cum[^1] - cum[j]) / dtMs);
  477:         }
  478:         float blendT = 0f;
  479:         float sigmaTarget;
  480:         if (float.IsFinite(v) && v > 0f)
  481:         {
  482:             float t = Math.Clamp((v - Mean2SpeedSlow) / MathF.Max(1e-3f, Mean2SpeedFast - Mean2SpeedSlow), 0f, 1f);
  483:             sigmaTarget = Mean2SigmaSlow + (Mean2SigmaFast - Mean2SigmaSlow) * t;
  484:             blendT = t;
  485:         }
  486:         else
  487:         {
  488:             sigmaTarget = Mean2SigmaSlow;   // 没时标/静止：按慢速（最稳）
  489:         }
  490:         cache.Mean2SigmaState = cache.Mean2SigmaState <= 0f
  491:             ? sigmaTarget
  492:             : cache.Mean2SigmaState + (sigmaTarget - cache.Mean2SigmaState) * 0.25f;
  493:         float sigma = MathF.Max(0.1f, cache.Mean2SigmaState);
  494: 
  495:         float lambdaTarget = Mean2TipBlendMax <= 0f ? 0f : Mean2TipBlendMax * blendT;
  496:         cache.Mean2BlendState = cache.Mean2BlendState < 0f
  497:             ? lambdaTarget
  498:             : cache.Mean2BlendState + (lambdaTarget - cache.Mean2BlendState) * 0.25f;
  499:         float lambda = Math.Clamp(cache.Mean2BlendState, 0f, 0.6f);
  500: 
  501:         // ---- 高斯权平均 ----
  502:         float dTip = cum[^1];
  503:         double sw = 0, sx = 0, sy = 0, sz = 0;
  504:         for (int k = 0; k < n; k++)
  505:         {
  506:             float d = dTip - cum[k];
  507:             double w = Math.Exp(-(d / sigma) * (d / sigma) * 0.5);
  508:             if (w < 0.01) continue;         // 权重已可忽略（列表按时间递增，d 递减）
  509:             var p = pts[k];
  510:             sw += w; sx += p.X * w; sy += p.Y * w; sz += p.Z * w;
  511:         }
  512:         if (sw <= 1e-9) return pts[^1];
  513:         var avg = new Vector3((float)(sx / sw), (float)(sy / sw), (float)(sz / sw));
  514: 
  515:         // ---- 可选：向原始末点混一点（λ 随速度）----
  516:         if (lambda > 0f)
  517:         {
  518:             var tip = pts[^1];
  519:             return avg + (tip - avg) * lambda;
  520:         }
  521:         return avg;
  522:     }
  523: 
  524:     // ---- M7：Xournal++ VelocityGaussian（速度高斯权重平均 + 收笔二次样条）----
  525:     //
  526:     // 行为口径来自 Xournal++ `src/core/control/tools/StrokeStabilizer.cpp` 的
  527:     // `VelocityGaussian` 与 `Active::finalizeStroke/quadraticSplineTo`（上游 GPL-2.0+；
  528:     // 本仓库只按行为自实现，未复制代码）：
  529:     //   · 每个输入事件记 位置/压力/速度（速度 = 与上一事件的距离 ÷ 两事件时标差 ms；
  530:     //     时标差为 0 记 1——上游原话 "timelaps == 0 → 1"）；
  531:     //   · 从新到旧加权求和：weight = exp(-S²/(2σ²))，S = 比它新的所有事件的**速度和**，
  532:     //     最新一个权重恒为 1；权重 < 0.01 时中断，并把更旧的事件**永久丢弃**；
  533:     //   · 输出加权平均（位置与压力），一进一出；
  534:     //   · 收笔（对应 stabilizerFinalizeStroke，默认 true）：从最后一个输出点向真实末点
  535:     //     接一条二次样条（控制点沿"远离前一个输出点"的方向、长度按上游公式夹在 |BC| 内），
  536:     //     再按上游的递归中点细分展成点（平直判据 1.0001 / 0.3px），最后补上真实末点。
  537:     //
  538:     // 外壳适配（两处，其余一字不改）：
  539:     //   ① 时标为负（设备时标回退）时同样记 1ms——上游用无符号整数会回绕成巨值，
  540:     //      本引擎各模式统一防回退，这里取等效的"忽略这次回退"；
  541:     //   ② 压感平直判据里的 0.1 是上游"压力×线宽"单位，这里按 |Δ压力|×线宽 比较。
  542:     private static bool BuildGauss(Stroke s, MotionCache cache)
  543:     {
  544:         var pts = s.Points;
  545:         for (int i = cache.GaussFed; i < pts.Count; i++)
  546:         {
  547:             float p = s.HasPressure ? pts[i].P : 0.5f;
  548:             double tMs = cache.Times[i] * 1000.0;   // 上游时标单位是 ms
  549: 
  550:             if (cache.GaussBuf.Count == 0)
  551:             {
  552:                 // 对应 recordFirstEvent：第一个事件速度记 0、只入缓冲；
  553:                 // 几何上它就是按下点（handler 已经落点），所以我们也直接输出它。
  554:                 cache.GaussBuf.Insert(0, new GaussEvent { X = pts[i].X, Y = pts[i].Y, Z = p, Velocity = 0f });
  555:                 cache.GaussLastTimestamp = tMs;
  556:                 cache.Out.Add(new Vector3(pts[i].X, pts[i].Y, p));
  557:                 continue;
  558:             }
  559: 
  560:             var last = cache.GaussBuf[0];

================================================================
### P5 Offline evaluator --pdmetrics (supply / eat / angle / overshoot)
FILE: src\InkTeach\DevTools\PdMetrics.cs   lines 1-183 of 183
================================================================
    1: using System.Numerics;
    2: using InkEngine;
    3: 
    4: namespace InkTeach;
    5: 
    6: /// <summary>
    7: /// **预测器离线评测**（`--pdmetrics`）：拿真实语料逐点过**当前预测器**，量四件事——
    8: /// **供给率 / 吃到率 / 角度误差 / 超前量**——让"参数改动"由数据说话（2026-10-08 大数据管线第二环）。
    9: ///
   10: /// 口径（都有出处）：
   11: ///   · **一步预测对比**：预测器在看到第 i-1 点为止的数据时，先要一个"下一步"的预测；
   12: ///     误差 = |预测点 − 真实第 i 点|；**吃到 = 1 − 平均误差 / 平均"不预测"基线**（同 `--predictdata` 老口径）。
   13: ///   · **角度误差** = 预测方向 vs 真实方向（三星/Google 专利："用户对角度误差比距离误差更敏感"）。
   14: ///   · **供给率** = 给得出预测点的比例（门 / 低速 / 断笔都会把它打下去——中文"折钩"多，这条要盯住）。
   15: ///   · **超前** = 预测越过真实点的像素（p95 兜底用）。
   16: ///   · `--sweep` 扫**弧长截断 ArcCap**（0 = 纯 Chromium 行为、6 = 出厂默认）。
   17: ///
   18: /// 用法（pwsh 7）：
   19: ///   InkTeach.exe --pdmetrics <语料.txt> [--dt 15] [--limit 20000] [--sweep]
   20: /// 语料格式 = `tools/datasets/Export-SCUT-onHCC.ps1` 的输出（`#sample` 行 + 每笔一行的 `x,y x,y`）。
   21: /// </summary>
   22: internal static class PdMetricsProbe
   23: {
   24:     private readonly record struct Pt(float X, float Y);
   25: 
   26:     public static int Run(string[] args)
   27:     {
   28:         string corpus = null;
   29:         float dt = 15f;                 // 采样间隔（ms）；SCUT 是 PDA 稀疏采样，先按 15ms 估
   30:         int limit = int.MaxValue;
   31:         bool sweep = false;
   32:         for (int i = 0; i < args.Length; i++)
   33:         {
   34:             if (args[i] == "--pdmetrics" && i + 1 < args.Length) corpus = args[i + 1];
   35:             else if (args[i] == "--dt" && i + 1 < args.Length && float.TryParse(args[i + 1], out var d)) dt = d;
   36:             else if (args[i] == "--limit" && i + 1 < args.Length && int.TryParse(args[i + 1], out var l)) limit = l;
   37:             else if (args[i] == "--sweep") sweep = true;
   38:         }
   39: 
   40:         if (string.IsNullOrWhiteSpace(corpus) || !File.Exists(corpus))
   41:         {
   42:             Console.WriteLine("  用法：--pdmetrics <语料.txt> [--dt 15] [--limit 20000] [--sweep]");
   43:             return 2;
   44:         }
   45: 
   46:         Console.WriteLine($"=== 预测器离线评测（--pdmetrics）===");
   47:         Console.WriteLine($"  语料：{corpus}");
   48:         Console.WriteLine($"  采样间隔假设 dt={dt:F0}ms（不预测基线 = 当前点 → 下一点的距离）");
   49: 
   50:         var samples = LoadCorpus(corpus, limit);
   51:         int pts = 0;
   52:         long total = 0;
   53:         foreach (var s in samples) { pts += s.Count; total++; }
   54:         Console.WriteLine($"  样本 {total} 条、点 {pts} 个");
   55:         Console.WriteLine();
   56:         Console.WriteLine("  弧长cap  | 供给率  吃到率  角度均值 角度p95 | 超前均值 超前p95");
   57:         Console.WriteLine("  ---------|----------------------------------|----------------");
   58: 
   59:         foreach (var cap in (sweep ? new[] { 0.0, 3.0, 6.0, 9.0, 12.0 } : new[] { 6.0 }))
   60:             RunConfig(samples, dt, cap);
   61: 
   62:         return 0;
   63:     }
   64: 
   65:     // ---------------------------------------------------------------- 单配置评测
   66: 
   67:     private static void RunConfig(List<List<Pt>> samples, float dt, double arcCap)
   68:     {
   69:         // 2026-10-15：评测对象 = 唯一预测器（线性，Chromium 同族；v6 已退役）。
   70:         // sweep 扫**弧长截断**（ArcCap；0 = 纯 Chromium 行为、6 = 出厂默认）——
   71:         // 它是这一版最关键的安全旋钮。
   72:         var p = new InkPredictorLinear
   73:         {
   74:             HorizonMs = Math.Clamp(dt, 1f, 200f),
   75:             ArcCap = arcCap,
   76:         };
   77:         var predBuf = new PredictedPoint[16];
   78: 
   79:         double sumErr = 0, sumBase = 0, sumAngle = 0, sumOver = 0;
   80:         long nErr = 0, nPoints = 0, nUnavail = 0;
   81:         var angles = new List<float>();
   82:         var overs = new List<float>();
   83: 
   84:         foreach (var pts in samples)
   85:         {
   86:             if (pts.Count < 3) continue;
   87:             p.Reset();
   88:             double t = 0;
   89:             p.Add(pts[0].X, pts[0].Y, t);
   90:             for (int i = 1; i < pts.Count; i++)
   91:             {
   92:                 var prev = pts[i - 1];
   93:                 var act = pts[i];
   94:                 nPoints++;
   95: 
   96:                 int n = p.Predict(predBuf);
   97:                 if (n > 0)
   98:                 {
   99:                     var tip = predBuf[n - 1];          // 最远那一点（= 地平线处）
  100:                     double err = Math.Sqrt((tip.X - act.X) * (tip.X - act.X) + (tip.Y - act.Y) * (tip.Y - act.Y));
  101:                     double baseLen = Math.Sqrt((act.X - prev.X) * (act.X - prev.X) + (act.Y - prev.Y) * (act.Y - prev.Y));
  102:                     sumErr += err; sumBase += baseLen;
  103: 
  104:                     // 角度误差：预测方向 vs 真实方向
  105:                     double pvx = tip.X - prev.X, pvy = tip.Y - prev.Y;
  106:                     double avx = act.X - prev.X, avy = act.Y - prev.Y;
  107:                     double pl = Math.Sqrt(pvx * pvx + pvy * pvy), al = Math.Sqrt(avx * avx + avy * avy);
  108:                     if (pl > 1e-3 && al > 1e-3)
  109:                     {
  110:                         double cos = Math.Max(-1.0, Math.Min(1.0, (pvx * avx + pvy * avy) / (pl * al)));
  111:                         float ang = (float)(Math.Acos(cos) * 180.0 / Math.PI);
  112:                         sumAngle += ang; angles.Add(ang);
  113:                     }
  114:                     // 超前：预测点越过真实点的像素（沿真实步方向投影）
  115:                     if (al > 1e-3)
  116:                     {
  117:                         double proj = (pvx * avx + pvy * avy) / al;
  118:                         if (proj > al)
  119:                         {
  120:                             float over = (float)(proj - al);
  121:                             sumOver += over; overs.Add(over);
  122:                         }
  123:                     }
  124:                     nErr++;
  125:                 }
  126:                 else nUnavail++;
  127: 
  128:                 t += dt;
  129:                 p.Add(act.X, act.Y, t);
  130:             }
  131:         }
  132: 
  133:         static string P95(List<float> a)
  134:         {
  135:             if (a.Count == 0) return "  -";
  136:             a.Sort();
  137:             return $"{a[(int)Math.Min(a.Count - 1, a.Count * 0.95)]:F1}";
  138:         }
  139: 
  140:         double eat = sumBase > 0 ? (1.0 - sumErr / sumBase) * 100.0 : 0;
  141:         double supply = nPoints > 0 ? 100.0 * nErr / nPoints : 0;
  142:         double angMean = angles.Count > 0 ? sumAngle / angles.Count : 0;
  143:         Console.WriteLine($"  {arcCap,7:F0}px | {supply,5:F1}%  {eat,5:F1}%  {angMean,6:F1}°  {P95(angles),6}°"
  144:                           + $" | {sumOver / Math.Max(1, nErr),7:F1}px {P95(overs),6}px");
  145:     }
  146: 
  147:     // ---------------------------------------------------------------- 语料读取
  148: 
  149:     /// <summary>
  150:     /// 读 `Export-SCUT-onHCC.ps1` 的输出（`#SCUT-onHCC v1` 头；`#sample …` 起一条；
  151:     /// 每笔一行 `x,y x,y …`；空行结束）。只取坐标，别的字段忽略。
  152:     /// </summary>
  153:     private static List<List<Pt>> LoadCorpus(string path, int limit)
  154:     {
  155:         var samples = new List<List<Pt>>();
  156:         var cur = new List<Pt>();
  157:         foreach (var raw in File.ReadLines(path))
  158:         {
  159:             var line = raw.Trim();
  160:             if (line.Length == 0)
  161:             {
  162:                 if (cur.Count >= 3)
  163:                 {
  164:                     samples.Add(cur);
  165:                     if (samples.Count >= limit) return samples;
  166:                 }
  167:                 cur = new List<Pt>();
  168:                 continue;
  169:             }
  170:             if (line.StartsWith('#')) continue;
  171:             foreach (var tok in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
  172:             {
  173:                 int comma = tok.IndexOf(',');
  174:                 if (comma <= 0) continue;
  175:                 if (float.TryParse(tok.AsSpan(0, comma), out var x)
  176:                     && float.TryParse(tok.AsSpan(comma + 1), out var y))
  177:                     cur.Add(new Pt(x, y));
  178:             }
  179:         }
  180:         if (cur.Count >= 3 && samples.Count < limit) samples.Add(cur);
  181:         return samples;
  182:     }
  183: }

================================================================
### P6.1 Prediction tail rendering
FILE: src\InkEngine\Rendering\Overlay.Ui.cs   lines 466-490 of 1441
================================================================
  466:     /// <summary>
  467:     /// B4 预测尾（`--predict2`）：**只画显示的"影子"**——独立的一小段几何、每帧重建，
  468:     /// 不进文档/存档/命中/撤销（它连 Stroke 都不是）。起点锚在"正在显示的平滑输出末点"上
  469:     /// （见 Engine.UpdatePredictTail），接头处连续；长度由引擎侧限速平滑——
  470:     /// 旧系统"突突跳"的正身（甩出去/缩回来）就是被这个限速和"断笔后缓慢回收"治的。
  471:     /// </summary>
  472:     private void DrawPredictTail(Color4 color, float width)
  473:     {
  474:         var eng = _app;
  475:         if (eng == null) return;
  476:         var pts = eng.PredictTailPoints;
  477:         if (pts.Count < 2) return;
  478:         using var geo = Gfx.D2DFactory.CreatePathGeometry();
  479:         using (var sink = geo.Open())
  480:         {
  481:             sink.BeginFigure(pts[0], FigureBegin.Hollow);
  482:             for (int i = 1; i < pts.Count; i++) sink.AddLine(pts[i]);
  483:             sink.EndFigure(FigureEnd.Open);
  484:             sink.Close();               // ⚠ 必须显式 Close：Dispose 不保证把几何封口（不封 = 空几何）
  485:         }
  486:         _ctx.DrawGeometry(geo, Brush(color), MathF.Max(1f, width), Gfx.StyleFor(StrokeDash.Solid));
  487:     }
  488: 
  489:     /// <summary>字形填充对象：逐条闭合轮廓 → even-odd 填充。</summary>
  490:     private void DrawGlyphStroke(Stroke s)

================================================================
### P6.2 Dirty-rect expansion for the tail
FILE: src\InkEngine\Rendering\Overlay.Frame.cs   lines 370-396 of 1724
================================================================
  370:             c.Add(app.PointerX - rad, app.PointerY - rad);
  371:             c.Add(app.PointerX + rad, app.PointerY + rad);
  372:             r.Add(CanvasRectToWindow(c));
  373:         }
  374: 
  375:         if (app.ActiveStroke != null)
  376:         {
  377:             r.Add(CanvasRectToWindow(app.ActiveStroke.PaddedBounds));
  378:             // B4（2026-10-08）：预测尾又回来了——它**伸在笔尖前面**，必须算进脏区，
  379:             // 否则被裁剪（那正是"尾巴在画、屏幕上看不见"的根因）。
  380:             if (app.PredictTailActive)
  381:             {
  382:                 var tb = RectF.Empty;
  383:                 foreach (var p in app.PredictTailPoints) tb.Add(p.X, p.Y);
  384:                 if (!tb.IsEmpty)
  385:                     r.Add(CanvasRectToWindow(tb.Inflate(MathF.Max(2f, app.PredictTailWidth))));
  386:             }
  387:         }
  388: 
  389:         // 呼出盘（Ctrl+Q）：固定画在盘心，但轨迹线跟着指针、内容随扇区变——
  390:         // 脏区按"盘 ＋ 投影 ＋ 盘下那行字 ∪ 当前指针"给（盘一转、线一动，旧像素才擦得掉）。
  391:         if (app.RadialPaletteActive)
  392:         {
  393:             float rad = (96f + app.FloatingTheme.ShadowReachLogical + 4f) * app.DpiScale;
  394:             var box = RectF.Empty;
  395:             box.Add(app.RadialCenterX - rad, app.RadialCenterY - rad);
  396:             box.Add(app.RadialCenterX + rad, app.RadialCenterY + rad);

================================================================
### P7.1 --predlinetest pure-algorithm self test
FILE: src\InkTeach\SelfTests\E2E\PredictLinear.cs   lines 1-111 of 111
================================================================
    1: using InkEngine;
    2: 
    3: namespace InkTeach;
    4: 
    5: internal sealed partial class App
    6: {
    7:     /// <summary>
    8:     /// 线性预测**纯算法**自检（`--predlinetest`，2026-10-15 加）：不需要真笔 / 屏幕 / 画东西，
    9:     /// 把 `InkPredictorLinear`（唯一预测器，交付件口径）的硬保证逐条钉住——
   10:     /// 弧长截断 ≤6px（跨速度/跨方向都成立）、地平线 21.3ms、方向门控、断笔重置、出厂参数。
   11:     ///
   12:     /// 分工：本测是"算法钉子"；尾的**屏幕级**行为（突突跳/急转残留）看 `--tailjumptest`。
   13:     /// </summary>
   14:     private void PredictLinearTest()
   15:     {
   16:         Console.WriteLine();
   17:         Console.WriteLine("=== 线性预测自检（纯算法）===");
   18:         int pass = 0, fail = 0;
   19:         void Check(string what, bool ok, string detail)
   20:         {
   21:             Console.WriteLine($"  {(ok ? "PASS" : "FAIL")}: {what,-44} {detail}");
   22:             if (ok) pass++; else fail++;
   23:         }
   24: 
   25:         var buf = new PredictedPoint[16];
   26: 
   27:         // ---- ① 直线匀速 1px/ms：裸外推 21.3px，被弧长截断钉在 6px ----
   28:         {
   29:             var p = new InkPredictorLinear();
   30:             p.Add(0, 0, 0); p.Add(5, 0, 5); p.Add(10, 0, 10);
   31:             int n = p.Predict(buf);
   32:             float tipX = n > 0 ? buf[n - 1].X - 10f : float.NaN;
   33:             Check("直线匀速：给点且在前方", n >= 1 && tipX > 0f, $"点数 {n}，位移 {tipX:F2}px");
   34:             Check("弧长硬保证：位移 ≤6px", n >= 1 && tipX <= 6.01f, $"{tipX:F2}px（上限 6）");
   35:             Check("时间单调递增且不超地平线",
   36:                   n >= 2 && buf[1].TimeMs > buf[0].TimeMs && buf[n - 1].TimeMs <= 10 + 21.3 + 0.01,
   37:                   n >= 2 ? $"{buf[0].TimeMs:F1} → {buf[n - 1].TimeMs:F1} ms（t0=10）" : "点不够");
   38:         }
   39: 
   40:         // ---- ② 慢速 0.1px/ms：外推只有 2.13px、未触顶 → 按真实距离给，末点落在地平线 ----
   41:         {
   42:             var p = new InkPredictorLinear();
   43:             p.Add(0, 0, 0); p.Add(1, 0, 10); p.Add(2, 0, 20);
   44:             int n = p.Predict(buf);
   45:             float tipX = n > 0 ? buf[n - 1].X - 2f : float.NaN;
   46:             Check("慢速：位移 = v·21.3 ≈ 2.13px", n >= 1 && MathF.Abs(tipX - 2.13f) < 0.05f, $"{tipX:F2}px");
   47:             Check("慢速：末点时间落在地平线（20+21.3）",
   48:                   n >= 1 && Math.Abs(buf[n - 1].TimeMs - 41.3) < 0.01, $"{buf[n - 1].TimeMs:F2}ms");
   49:         }
   50: 
   51:         // ---- ③ 极高速 10px/ms：位移仍 ≤6px（硬保证跨速度成立）----
   52:         {
   53:             var p = new InkPredictorLinear();
   54:             p.Add(0, 0, 0); p.Add(50, 0, 5); p.Add(100, 0, 10);
   55:             int n = p.Predict(buf);
   56:             float tipX = n > 0 ? buf[n - 1].X - 100f : float.NaN;
   57:             Check("极高速：位移仍 ≤6px（裸外推 213px）", n >= 1 && tipX <= 6.01f, $"{tipX:F2}px");
   58:         }
   59: 
   60:         // ---- ④ 急转 90°：预测沿**新方向**（不沿旧方向甩），弧长仍 ≤6px ----
   61:         {
   62:             var p = new InkPredictorLinear();
   63:             p.Add(0, 0, 0); p.Add(12, 0, 4); p.Add(24, 0, 8); p.Add(36, 0, 12);  // 向右 3px/ms
   64:             p.Add(36, 12, 16);                                                    // 急转 90°：向下
   65:             int n = p.Predict(buf);
   66:             float dx = n > 0 ? buf[n - 1].X - 36f : float.NaN;
   67:             float dy = n > 0 ? buf[n - 1].Y - 12f : float.NaN;
   68:             float len = n > 0 ? MathF.Sqrt(dx * dx + dy * dy) : float.NaN;
   69:             Check("急转 90°：沿新方向（向下）走", n >= 1 && dy > 0.5f && MathF.Abs(dx) < 2f, $"Δ=({dx:F2},{dy:F2})");
   70:             Check("急转 90°：弧长仍 ≤6px", n >= 1 && len <= 6.01f, $"{len:F2}px");
   71:         }
   72: 
   73:         // ---- ⑤ 方向门控（DirFloor=0）：连续两次急转后 DirEma 超线 → 本帧直接不预测 ----
   74:         {
   75:             var p = new InkPredictorLinear();
   76:             p.Add(0, 0, 0);
   77:             float x = 0, y = 0, t = 0, ang = 0;
   78:             for (int seg = 1; seg <= 3; seg++)
   79:             {
   80:                 if (seg > 1) ang += 80f * MathF.PI / 180f;   // 每段比上一段转 80°
   81:                 x += 20f * MathF.Cos(ang); y += 20f * MathF.Sin(ang); t += 4;
   82:                 p.Add(x, y, t);
   83:             }
   84:             int n = p.Predict(buf);
   85:             Check("方向门控：连续急转后本帧不预测", n == 0, $"点数 {n}，DirEma = {p.DirEma:F2}");
   86:         }
   87: 
   88:         // ---- ⑥ 断笔：相邻间隔 >40ms 重置轨迹（本帧不预测）----
   89:         {
   90:             var p = new InkPredictorLinear();
   91:             p.Add(0, 0, 0); p.Add(5, 0, 5); p.Add(10, 0, 10);
   92:             p.Add(10, 0, 60);                                    // 间隔 50ms > MaxGapMs(40) → 重置
   93:             int n = p.Predict(buf);
   94:             Check("断笔：间隔 >40ms 重置（本帧不预测）", n == 0 && p.Count == 1, $"点数 {n}，Count = {p.Count}");
   95:         }
   96: 
   97:         // ---- ⑦ 出厂参数钉子（交付件口径；改它们要连这里一起解释清楚）----
   98:         {
   99:             var d = new InkPredictorLinear();
  100:             Check("出厂参数：地平线 21.3（引擎按刷新率覆盖）/ 弧长顶 6 / 半径顶 12",
  101:                   Math.Abs(d.HorizonMs - 21.3) < 1e-9 && Math.Abs(d.ArcCap - 6.0) < 1e-9
  102:                   && Math.Abs(d.MaxDistance - 12.0) < 1e-9,
  103:                   $"{d.HorizonMs} / {d.ArcCap} / {d.MaxDistance}（21.3 = 未缩放参考值）");
  104:             Check("出厂默认一阶（UseAcceleration = false）", !d.UseAcceleration, "Chromium 二阶默认关（噪声大）");
  105:         }
  106: 
  107:         Console.WriteLine();
  108:         Console.WriteLine(fail == 0 ? $"  PASS: 线性预测正确（{pass} 项）" : $"  FAIL: {fail} 项不对");
  109:         _quit = true;
  110:     }
  111: }

================================================================
### P7.2 --tailjumptest device-rhythm self test with thresholds
FILE: src\InkTeach\DevTools\App.Dev.Smooth.cs   lines 440-570 of 624
================================================================
  440:     /// 是**突发**的（报几个点、停一下、再报几个点）。来一阵好数据 → 末速度算得大 →
  441:     /// 尾巴甩到前面；间隔一超 `MaxGapMs`(20ms) → 速度清零 → 尾巴没了；再来数据又甩出来。
  442:     ///
  443:     /// 判据是**笔尖的逐帧轨迹**（品红墨的最右列）：
  444:     ///   · `往前跳的最大幅度`：一帧里笔尖突然前进多少；
  445:     ///   · `往后退的次数 / 最大后退`：尾巴消失时笔尖会**缩回去**——这就是"突突"的正身。
  446:     /// 对照组 `--off` 应当明显更稳（这就是这条测试的自证）。
  447:     /// 测试**自己摆状态**（不依赖启动默认值）：默认测"开预测"，`--off` 测对照。
  448:     /// </summary>
  449:     // [重启 2026-10-08] B4 预测尾"突突跳"检测（老系统 2026-10-05 停用，本次接回新尾）：
  450:     // 新尾的纪律（长度限速 + 断笔后缓慢回收）就是对着下面这段"机理"修的。
  451:     private void TailJumpTest(bool noisy = false, bool predictOff = false)
  452:     {
  453:         Console.WriteLine();
  454:         Console.WriteLine("=== 预测尾“突突跳”检测（合成鼠标，突发节奏）===");
  455:         // 测试自己摆状态（不依赖启动默认值）：默认测"开预测"，`--off` 测对照
  456:         bool predOn = !predictOff;
  457:         global::InkEngine.InkEngine.PredictTailEnabled = predOn;
  458:         Console.WriteLine($"  预测={(predOn ? "开" : "关（对照）")}；节奏={(noisy ? "忽大忽小 + 间隔不齐（像真鼠标）" : "固定步长 + 每 4 点一停")}");
  459: 
  460:         // ── B4.2（2026-10-08 真机反馈）：**急转**时不许留"旧方向"的尾（**纯引擎，不走屏幕/合成鼠标**，
  461:         //    所以放在 SkipIfNoSyntheticInput 之前——鼠标忙的时候这项也照样能跑）───────────
  462:         //   用户（学校大屏 + 手写板）："写快的时候急转/急拐弯，偶尔会跳一下"。
  463:         //   机理：旧方向的尾留在屏幕上、再按慢速率缩回 = 那一"跳"。
  464:         //   现在两道防线：预测器自己的**方向自适应弧长收缩**（2026-10-15 线性预测内置；
  465:         //   急转那一帧的尾长按方向不稳度自动缩）+ 失效快收（n=0 时 0.72px/ms）。
  466:         //   快写向右 → 急转 75° → 两帧内"沿旧方向伸出"要 ≤4px。
  467:         if (predOn)
  468:         {
  469:             Doc.Clear();
  470:             Doc.ClearHistory();
  471:             float bx = 400f, by = 300f;
  472:             DwellBeginForTest(bx, by);
  473:             double t0 = NowMs;
  474:             for (int i = 1; i <= 20; i++)          // 快写：4ms 一点、每点 12px（=3px/ms，正高速）
  475:             {
  476:                 NowMs = t0 + i * 4;
  477:                 DwellMoveForTest(bx + i * 12f, by);
  478:             }
  479:             UpdatePredictTail(); UpdatePredictTail(); UpdatePredictTail();
  480:             bool hadTail = PredictTailActive;
  481:             float rad = 75f * MathF.PI / 180f;     // 急转 75°：向下
  482:             for (int k = 1; k <= 2; k++)
  483:             {
  484:                 NowMs = t0 + (20 + k) * 4;
  485:                 DwellMoveForTest(bx + 240f + 12f * k * MathF.Cos(rad),
  486:                                        by + 12f * k * MathF.Sin(rad));
  487:             }
  488:             UpdatePredictTail(); UpdatePredictTail();
  489:             float lastX = bx + 240f + 24f * MathF.Cos(rad);
  490:             float lead = float.MinValue;
  491:             foreach (var pt in PredictTailPoints) lead = MathF.Max(lead, pt.X - lastX);
  492:             if (lead == float.MinValue) lead = 0f; // 尾收干净了：更谈不上"旧方向残留"
  493:             bool turnOk = hadTail && lead <= 4f;
  494:             Console.WriteLine($"  急转 75°：转前尾={(hadTail ? "有" : "无")}；"
  495:                               + $"转后沿旧方向最远伸出 {lead:F1}px（要求 ≤4）");
  496:             Console.WriteLine(turnOk
  497:                 ? "  PASS: 急转处没有'旧方向'的尾残留"
  498:                 : $"  FAIL: 急转处残留旧方向的尾 {lead:F1}px（或转前尾就没长出来）");
  499:             DwellEndForTest();
  500:             Doc.Clear();
  501:             Doc.ClearHistory();
  502:         }
  503: 
  504:         if (SkipIfNoSyntheticInput("预测尾跳跃检测（需要合成鼠标）")) { _quit = true; return; }
  505: 
  506:         BoardOn = true;
  507:         Doc.Clear();
  508:         Doc.ClearHistory();
  509:         Tool = Tool.Pen;
  510:         PassThrough = false;
  511:         SetColorFromUi(new Color4(1f, 0f, 1f, 1f));      // 品红：和光标/白底分得开
  512:         Doc.InvalidateAll();
  513:         SettleFrames(200);
  514: 
  515:         float y0 = _virtualY + _virtualH * 0.5f;
  516:         float x0 = _virtualX + 400f;
  517:         const int N = 60;
  518: 
  519:         // 先把这一步的"步长 + 间隔"定下来（确定性）：忽大忽小的步长是**鼠标加速**的样子，
  520:         // 不齐的间隔是**报点节奏**的样子，两者一起才逼得出"尾巴一出一进"。
  521:         var rnd = new Random(20260928);
  522:         var steps = new float[N];
  523:         var gaps = new int[N];
  524:         float total = 0f;
  525:         for (int i = 0; i < N; i++)
  526:         {
  527:             steps[i] = noisy ? 2f + (float)rnd.NextDouble() * 32f : 30f;
  528:             gaps[i] = noisy ? 6 + rnd.Next(36) : (i % 4 == 3 ? 60 : 8);
  529:             total += steps[i];
  530:         }
  531: 
  532:         int bandW = (int)(total + 220f), bandH = 120;
  533:         int bandX = (int)(x0 - 60f), bandY = (int)(y0 - bandH * 0.5f);
  534:         var buf = new byte[bandW * bandH * 4];
  535: 
  536:         SendMouse((int)x0, (int)y0, 0);
  537:         SettleFrames(120);
  538:         SendMouse((int)x0, (int)y0, Native.MOUSEEVENTF_LEFTDOWN);
  539:         SettleFrames(60);
  540: 
  541:         var tip = new List<(double t, float x)>();
  542:         var sentAt = new List<(double t, float x)>();   // 每个采样时刻"最后报的坐标"（算前沿-报点差）
  543:         int sent = 0;
  544:         float cx = x0;
  545:         double nextMove = NowMs;
  546:         int tailFrames = 0;                      // 诊断：预测尾处于激活状态的帧数
  547:         while (!_quit && sent < N)
  548:         {
  549:             if (NowMs >= nextMove)
  550:             {
  551:                 cx += steps[sent];
  552:                 sent++;
  553:                 SendMouse((int)cx, (int)y0, 0);
  554:                 nextMove = NowMs + gaps[sent - 1];
  555:             }
  556:             SettleFrames(1);                     // 一拍 ≈ 一帧：保证"报点间隔"真的落在
  557:                                                  // MaxGapMs(40ms) 以内——不然预测器每拍都被
  558:                                                  // 断笔重置，尾巴永远长不出来，测试什么都测不到
  559:             if (PredictTailActive) tailFrames++;
  560:             if (ScreenProbe.CaptureRegionInto(buf, bandX, bandY, bandW, bandH))
  561:             {
  562:                 int col = MaxInkColumn(buf, bandW, bandH, minRun: 5);
  563:                 tip.Add((NowMs, col >= 0 ? bandX + col : float.NaN));
  564:                 sentAt.Add((NowMs, cx));
  565:             }
  566:         }
  567:         SendMouse((int)cx, (int)y0, Native.MOUSEEVENTF_LEFTUP);
  568:         SettleFrames(200);
  569: 
  570:         float maxFwd = 0f, maxBack = 0f;
