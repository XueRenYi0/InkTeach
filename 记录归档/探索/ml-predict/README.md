# _ml-predict —— DL 笔迹预测实验工作区

> 目标：训一个"保守型"实时笔尖预测器（公开数据起步，真机黑匣子数据微调/验收）。
> 验收规格：见 `SPEC.md`（先写死后看结果）。**不碰 InkTeach 产品代码**。

## 目录

```
_ml-predict\
  SPEC.md              验收规格（A 阶段 UCI 离线 / B 阶段 真机 px）
  RESULTS.md           批次对比表（collect.py 自动生成）
  run_train.ps1        训练启动：.\run_train.ps1 v0 [--epochs 60 ...]
  run_eval_extra.ps1   跨域评测：.\run_eval_extra.ps1 -File <记录.txt> [-Model runs/v0/model.pt]
  code\
    inkdata.py         数据加载（UCI / reclive）+ 特征窗口化
    model.py           小 GRU（μ + logσ 多视界）
    train.py           训练 + 基线对打 + 报告（runs\<name>\report.md）
    eval_extra.py      真机/合成记录（B/S/E）上的 px 口径评测
    collect.py         汇总 runs\* → RESULTS.md
  data\
    uci\               UCI Character Trajectories（mixoutALL_shifted.mat）
    reclive\           真机黑匣子记录放这儿（--reclive 产物）
  runs\               每批：model.pt / config（在 model.pt 里）/ metrics.json / report.md / train.log
```

## 环境

- Python 3.12（用户级安装：`%LOCALAPPDATA%\Programs\Python\Python312\python.exe`）
- torch 2.14.1+cpu / numpy 2.4.4 / scipy 1.18.1（清华镜像装的）
- 训练用 CPU（半核），无需 GPU。

## 常用命令（pwsh）

```powershell
cd C:\Users\LHL-XZX\Desktop\软件\_ml-predict
.\run_train.ps1 v0                         # 训练 v0
.\run_train.ps1 v1 --hidden 128 --hist 24  # v1（示例）
.\run_eval_extra.ps1 -File "..\_数据集\bb-test-急转.txt"
.\run_eval_extra.ps1 -File "data\reclive\InkTeach-reclive-xxx.txt"
& "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe" code\collect.py   # 刷新 RESULTS.md
```

## 数据事实（备忘）

- UCI Character Trajectories：单写手、20 类字母、2858 段、200Hz（dt=5ms）；存档为**速度序列**（积分成坐标）；
  无物理单位（报告用相对口径）。`consts.datanorm=[48.87, 74.19, 22.67]` 只作背景信息。
- SCUT 语料**没有时间戳**，不能用于本任务（时间相关评测走 UCI 与真机）。
- 黑匣子记录格式：`#InkTeach input v1` + `B t x y p ptype` / `S t x y p` / `E t`（毫秒、画布像素）。
