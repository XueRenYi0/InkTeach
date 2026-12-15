# 图片 OCR / 题卡 · 中文卷面 22 张（关思考版）

- OCR 成功：22/22；OCR 两次一致：15/22
- 题卡两次都成功：19/22；单次耗时 中位 2.6s，范围 1.6–3.5s
- 题干/选项/答案 两次一致：0/22

| 样本 | OCR | 秒 | 字数 | OCR一致 | 题卡x2 | 秒 | 数字保留 | 需核对 | 两次差异字段 |
|---|---|---|---|---|---|---|---|---|---|
| img01 | True | 1.55 | 335 | True | ✓ | 2.71/2.71 | 1.0 | False | analysis |
| img02 | True | 1.21 | 236 | True | ✓ | 2.76/2.74 | 0.9 | True | analysis |
| img03 | True | 1.39 | 318 | True | ✗ | 3.13/2.81 | None | None | stem,options,answer,analysis,knowledge |
| img04 | True | 1.5 | 309 | False | ✓ | 2.09/1.96 | 1.0 | False | analysis |
| img05 | True | 1.7 | 327 | True | ✓ | 2.34/2.57 | 0.83 | False | analysis,knowledge |
| img06 | True | 1.65 | 397 | True | ✓ | 2.67/2.58 | 0.83 | False | answer,analysis |
| img07 | True | 1.18 | 278 | False | ✓ | 1.56/2.55 | 0.86 | False | analysis,knowledge |
| img08 | True | 1.74 | 360 | False | ✓ | 2.68/3.2 | 1.0 | False | analysis |
| img09 | True | 1.47 | 307 | True | ✓ | 2.9/2.51 | 1.0 | True | analysis |
| img10 | True | 1.78 | 461 | False | ✓ | 2.6/2.56 | 1.0 | False | answer,analysis,knowledge |
| img11 | True | 1.37 | 276 | True | ✗ | 2.69/2.29 | None | None | stem,options,answer,analysis,knowledge |
| img12 | True | 1.32 | 252 | True | ✗ | 3.51/2.75 | None | None | stem,options,answer,analysis,knowledge |
| img13 | True | 1.55 | 355 | True | ✓ | 2.8/3.46 | 0.82 | False | stem,answer,analysis,knowledge |
| img14 | True | 1.78 | 460 | False | ✓ | 1.95/2.07 | 0.88 | False | analysis |
| img15 | True | 1.39 | 302 | True | ✓ | 2.66/2.63 | 1.0 | False | answer,analysis,knowledge |
| img16 | True | 1.43 | 302 | True | ✓ | 2.43/2.42 | 1.0 | False | analysis,knowledge |
| img17 | True | 1.68 | 320 | True | ✓ | 2.8/2.59 | 1.0 | False | analysis |
| img18 | True | 1.4 | 345 | True | ✓ | 2.52/3.12 | 1.0 | False | answer,analysis |
| img19 | True | 1.35 | 297 | True | ✓ | 2.28/2.71 | 1.0 | False | stem,answer,analysis |
| img20 | True | 1.67 | 367 | False | ✓ | 3.32/2.58 | 1.0 | False | analysis |
| img21 | True | 1.54 | 335 | False | ✓ | 2.78/2.74 | 1.0 | False | answer,analysis |
| img22 | True | 1.46 | 333 | True | ✓ | 2.48/3.07 | 1.0 | False | answer,analysis |