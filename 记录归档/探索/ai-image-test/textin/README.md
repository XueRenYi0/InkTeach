# 合合 TextIn xParse 实测记录（2026-11-11）

账号：`x-ti-app-id` + `x-ti-secret-code` 已存入项目根 `API-KEYS.local.json`（id=`textin`），
**没有写进仓库、也没有写进本文档**。

## 结论

**不做“图片→题卡”的默认，也不做备选。** 原因两条：

1. **它不区分手写**：红笔批改、答案、草稿全按正文读进来。img21 一张读出 2809 字，
   而 `qwen3.5-ocr` 只有 335 字——多出来的几乎全是手写和页边杂字。
2. **贵**：xParse 按页计费 **0.35 T币/页（1T币=1元）≈ 0.35 元/页**，
   是 `qwen3.5-ocr`（≈0.0014 元/张）的 **约 250 倍**。

它的优点是**公式 LaTeX 很漂亮**（`\frac`、上下标、`$...$` 都规范），
但只适合“干净的印刷页/PDF”，不适合老师手机拍的、写满批改的卷面。

## 接口

- 同步解析：`POST https://api.textin.com/api/v1/xparse/parse/sync`（multipart，字段名 `file`）
- 鉴权：`x-ti-app-id`、`x-ti-secret-code` 两个请求头
- 返回：`data.markdown`（含 `$...$` / `$$...$$`）+ `data.elements`（带坐标）

## 实测（6 张中文卷面，默认配置）

| 样本 | 耗时 | 输出字数 | `$` 个数 | 数字保留 | 备注 |
|---|---|---|---|---|---|
| img01 | 1.50s | 593 | 36 | 1.0 | 手写/草稿全读进来 |
| img02 | 0.93s | 358 | 24 | 1.0 | 红笔 `r₁=2`、`M(4,3)` 混进正文 |
| img05 | 0.91s | 255 | 6 | 0.833 | 把【答案】BD 和手写 `P163` 也读了 |
| img10 | 0.91s | 292 | 8 | 1.0 | 三题都在，但重复一行“D的轨迹方程为.” |
| img13 | 1.00s | 279 | 2 | 1.0 | 页脚/版外杂字（“班级/作/圆/单选…”）也读了 |
| img21 | 3.03s | 2809 | 146 | 1.0 | 手写答案整段混入，字数 8 倍于 qwen |

## 和 `qwen3.5-ocr` 的分工建议

| 场景 | 用谁 |
|---|---|
| 手机拍卷面（有红笔/草稿） | `qwen3.5-ocr` |
| 干净印刷页 / 电子 PDF，公式多 | TextIn xParse 可以，但 0.35 元/页 |
| 先把卷面“去手写”再解析 | 百度去手写V2（0.13）+ TextIn（0.35）＝ 0.48 元/页，仍不划算 |

## 试过的变体（都不能去手写）

- `engine_params.parse_mode = "vlm"`：1.9s，输出与默认一致，仍含手写；
- `engine_params.formula_level = 1`：0.9s，同上。

## 文件

- `img01.md` … `img21.md`：去 HTML 注释后的 markdown
- `img*.json`：原始返回（elements + markdown）
- `variant_vlm.md` / `variant_formula1.md`：两个配置变体
- `results.json`：耗时/字数/数字保留
- 脚本：`reports/ai-image-test/textin_bench.py`、`textin_variants.py`
