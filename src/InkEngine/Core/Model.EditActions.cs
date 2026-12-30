// [职责] 撤销/重做动作（Add/Remove/Erase/Transform/SetProp 等）。
// [测试] --unittest EditAction / --edittest

using System;
using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkEngine;

internal abstract class EditAction
{
    public abstract void Undo(InkDocument doc);
    public abstract void Redo(InkDocument doc);

    /// <summary>这次改动**之前**对象占了哪块（画布坐标）。</summary>
    public virtual RectF AffectedBefore => RectF.Empty;

    /// <summary>改动**之后**占哪块。</summary>
    public virtual RectF AffectedAfter => RectF.Empty;

    /// <summary>要重绘的区域 = 两者并集。旧位置要擦、新位置要画，缺一个就留残影。</summary>
    public RectF AffectedUnion
    {
        get { var r = AffectedBefore; r.Add(AffectedAfter); return r; }
    }

    /// <summary>
    /// 这条动作**自己往 `doc.Dirty` 里加矩形**，不要 `Commit` / `Undo` / `Redo`
    /// 再用 <see cref="AffectedUnion"/> 补一次。默认 false。
    ///
    /// 现在只有"改几何"（拖直线端点）那一条为真：它要加的是"旧位、新位**各一个**矩形"，
    /// 而不是两者的**并集**——对一条横跨屏幕的直线，并集几乎等于整屏（≈96 块），
    /// 而旧、新各一个各只压十几块，差约 8 倍（见 计划-图形工具.md 8.1②）。
    /// </summary>
    public virtual bool SelfManagesDirty => false;

    /// <summary>
    /// 这条动作**引用着多少条笔画**。撤销栈的内存成本主要就在这里：
    /// "删掉/清空"之后笔画并没有消失，只是从文档挪到了撤销栈里——撤销能还原，
    /// 代价就是这些笔画必须一直活着。
    /// </summary>
    public virtual int HeldStrokes => 0;
}

/// <summary>一组对象占的总区域。加入、移除、改位置都只是"方向不同"，算法一样。</summary>
internal static class EditRegion
{
    public static RectF Of(IEnumerable<Stroke> strokes)
    {
        var r = RectF.Empty;
        foreach (var s in strokes) r.Add(s.PaddedBounds);
        return r;
    }
}

internal sealed class AddStrokesAction : EditAction
{
    public readonly List<Stroke> Strokes = new();
    public override int HeldStrokes => Strokes.Count;
    public override void Undo(InkDocument doc) { foreach (var s in Strokes) doc.RemoveStroke(s); }
    public override void Redo(InkDocument doc) { foreach (var s in Strokes) doc.AppendStroke(s); }
    public override RectF AffectedAfter => EditRegion.Of(Strokes);
}

/// <summary>
/// **停顿成型**：把用户手画的那一笔换成规整图形，**一步撤销、撤了回到手绘原迹**
///（见 计划-图形工具.md §四十二）。
///
/// 为什么不用 <see cref="AddStrokesAction"/>：那条路撤销之后是"图形没了、什么都不剩"——
/// 用户手画的那一笔就永远找不回来了。而"停顿变"是**默认开**的功能，变的又不是用户明确
/// 要的形状（他只是在写字 / 画草图），所以必须留一条"这是我看错了"的退路：
/// 按一次 Ctrl+Z 回到**自己画的那一笔**，而不是回到空白。
/// （InkClass 的"替换型历史"就是干这个的，见 §42.1。）
///
/// 注意手绘原迹**从来没进过文档**（停顿是在笔还按着的时候就触发、当场把它换掉的），
/// 所以它只活在这条记录里 —— `HeldStrokes` 因此是 2。
/// </summary>
internal sealed class DwellShapeAction : EditAction
{
    public Stroke Shape;      // 变出来的图形（已经在文档里）
    public Stroke Ink;        // 手绘原迹
    public int Index;         // 提交时的层序：撤销要把原迹放回**同一个位置**

    /// <summary>**两笔成型**时的**第一笔原迹**（用户 2026-09-25 定的"画两支就是双曲线"）。
    /// 非 null 时：撤销要**一步把两笔都放回去**（"一步回两笔手绘"），重做要**一步把两笔都收走**。
    /// 为什么不开一个新动作类：这条路和"一笔 → 一个图形"**是同一条路**，
    /// 只多了一笔原迹 —— 新开一个类等于把同一段记账抄一遍（同一个坑这个仓库踩过好几次）。
    /// </summary>
    public Stroke Ink2;
    public int Index2;

    public override int HeldStrokes => Ink2 == null ? 2 : 3;

    public override void Undo(InkDocument doc)
    {
        doc.RemoveStroke(Shape);
        // 先放第二笔、再放第一笔 —— 和提交时"先收第一笔"的顺序**反着来**，
        // 这样两笔回到文档里仍是原来那个相对次序。
        if (Ink2 != null) doc.InsertStroke(Index2, Ink2);
        doc.InsertStroke(Index, Ink);
    }

    public override void Redo(InkDocument doc)
    {
        doc.RemoveStroke(Ink);
        if (Ink2 != null) doc.RemoveStroke(Ink2);
        doc.InsertStroke(Index, Shape);
    }

    // 两个方向都要重绘（旧位置擦、新位置画），所以前后**都**算上：
    // 少了任何一半，屏幕上都会留一条"擦不掉的旧墨"或"看不见的新墨"。
    public override RectF AffectedBefore =>
        Ink2 == null ? EditRegion.Of(new[] { Ink }) : EditRegion.Of(new[] { Ink, Ink2 });
    public override RectF AffectedAfter => EditRegion.Of(new[] { Shape });
}

/// <summary>
/// 把几步合成**一步撤销**。现在只有一个用处：**拖出副本**（插入副本 + 移动副本）——
/// 用户拖错了一下，按一次撤销就该回到"什么都没发生"。
///
/// 约定和别的动作一样：**效果已经应用过了**，这里只负责记账；撤销时反着放回去。
/// </summary>
internal sealed class CompoundAction : EditAction
{
    public readonly List<EditAction> Steps = new();

    public override int HeldStrokes
    {
        get { int n = 0; foreach (var a in Steps) n += a.HeldStrokes; return n; }
    }

    public override RectF AffectedBefore
    {
        get { var r = RectF.Empty; foreach (var a in Steps) r.Add(a.AffectedBefore); return r; }
    }

    public override RectF AffectedAfter
    {
        get { var r = RectF.Empty; foreach (var a in Steps) r.Add(a.AffectedAfter); return r; }
    }

    public override void Undo(InkDocument doc)
    {
        for (int i = Steps.Count - 1; i >= 0; i--) Steps[i].Undo(doc);
    }

    public override void Redo(InkDocument doc)
    {
        foreach (var a in Steps) a.Redo(doc);
    }
}

internal sealed class RemoveStrokesAction : EditAction
{
    public readonly List<(int index, Stroke stroke)> Items = new();
    public override int HeldStrokes => Items.Count;
    public override void Undo(InkDocument doc) { foreach (var it in Items) doc.InsertStroke(it.index, it.stroke); }
    public override void Redo(InkDocument doc) { foreach (var it in Items) doc.RemoveStroke(it.stroke); }
    public override RectF AffectedBefore => EditRegion.Of(Items.Select(it => it.stroke));
}

/// <summary>
/// 像素橡皮：往笔画的**擦除区间表**里加区间（见 <see cref="Stroke.Erased"/>）。
///
/// 一条记录 = 一条**原本就存在**的笔画，两种情况：
///   · 还在（只是被擦掉了几段）→ 撤销就是把区间表换回 Before、重做换回 After；
///   · 整条被擦没了（图形、或细笔整条落在块里）→ 从文档里拿走，撤销时按 Anchor 放回去。
///
/// 一次拖拽 = 一条记录（不管擦到几条、擦了几刀），所以"擦一次 = 一步撤销"照旧。
///
/// 和上一版（把笔迹拆成几个新对象）比，这里少了一大堆麻烦：对象不动，就没有
/// "碎片又被人擦到要并回去""撤销时把上一版碎片放回来"这些事情，`Id` 也保持不变。
/// </summary>
internal sealed class EraseIntervalsAction : EditAction
{
    internal sealed class Item
    {
        public Stroke S;
        /// <summary>这一笔**原本**的擦除区间表（撤销时换回来）。</summary>
        public List<(float a, float b)> Before = new();
        /// <summary>这一笔**擦完之后**的擦除区间表（重做时换回来）。</summary>
        public List<(float a, float b)> After = new();
        /// <summary>整条被擦没了 → 从文档里拿走（撤销要放回去），Anchor 是它的位置。</summary>
        public bool Removed;
        public int Anchor;
        /// <summary>这一次真正变了的那一块（撤销/重做也用它当脏区，别整条重画）。</summary>
        public RectF Paint = RectF.Empty;

        /// <summary>
        /// 撤销时要还原成什么。默认就是 <see cref="S"/>；**图形被熔成笔迹时记的是原来那个图形**
        /// （S 已经换成熔出来的笔迹了）。
        /// </summary>
        public Stroke UndoOriginal;

        /// <summary>
        /// 图形熔成墨时**熔出来的那一整组**（<see cref="S"/> 只是其中的第一笔，只为让
        /// 调用方能用 <c>Strokes.IndexOf</c> 找到位置）。null = 这条记录不是"熔图形"来的。
        ///
        /// 为什么要一整组：一个图形可能对应屏幕上好几笔（长方体 12 条棱、圆柱 5 笔、
        /// 双曲线两支＋两条渐近线），熔出来必须逐笔对应才不会"虚线变实线 / 凭空多出线"
        /// （见 <see cref="Stroke.MeltToInkParts"/>）。
        /// </summary>
        public List<Stroke> Melted;
    }

    public readonly List<Item> Items = new();

    /// <summary>这一批真正需要重画的范围（画布坐标，由 EraseRectAt 累加）。</summary>
    public RectF Paint = RectF.Empty;

    public Item FindItem(Stroke s)
    {
        for (int i = 0; i < Items.Count; i++)
            if (ReferenceEquals(Items[i].S, s)) return Items[i];
        return null;
    }

    /// <summary>一次拖拽里同一笔被擦了好几刀：并到同一条记录上（Before 保持最初那份）。</summary>
    public Item Touch(Stroke s)
    {
        var it = FindItem(s);
        if (it != null) return it;
        it = new Item { S = s, Before = new List<(float a, float b)>(s.Erased) };
        Items.Add(it);
        return it;
    }

    /// <summary>
    /// 算完发现"这一刀其实什么也没改变"（粗筛进来的、或者这一段早就被擦过了）：
    /// 把**刚刚新建**的这条记录撤掉，别让撤销栈里多出一步空操作。
    /// 调用方负责只在"这条记录是这一刀才建的"时候调——已经改过的那种不能丢。
    /// </summary>
    public void Drop(Item it) => Items.Remove(it);

    public override int HeldStrokes => Items.Count;

    /// <summary>
    /// 只报"真正变化的那一块"。基类默认拿动过的对象的包围盒并集当脏区，那太粗了：
    /// 一条笔迹被擦掉中间一小段，框外的墨一点没变，按整条标脏会把这条墨跨过的每一块
    /// 都拖去重画（实测一万笔时每步重画 11.3 块，而橡皮只盖住 2~4 块）。
    /// </summary>
    public override RectF AffectedBefore => Paint;
    public override RectF AffectedAfter => Paint;

    public override void Undo(InkDocument doc) => Apply(doc, restored: true);
    public override void Redo(InkDocument doc) => Apply(doc, restored: false);

    private void Apply(InkDocument doc, bool restored)
    {
        // ① 区间表换回去（撤销）/ 换回来（重做）。
        foreach (var it in Items)
            doc.SetErased(it.S, restored ? it.Before : it.After, it.Paint);

        // ② 整条被擦没的那些：撤销时放回去、重做时再拿走。
        //
        // 位置用 Anchor——"排在这一笔前面的、没被本批拿走的笔画有几条"。下标在拖动过程中
        // 一直在变（每拿走一条，后面的就少 1），只有这个数不变，所以按它插回去不会错位。
        _removed.Clear();
        foreach (var it in Items) if (it.Removed) _removed.Add(it);
        if (_removed.Count == 0) return;

        _removed.Sort((x, y) => x.Anchor.CompareTo(y.Anchor));
        if (restored)
        {
            int inserted = 0;
            foreach (var it in _removed)
                doc.InsertStroke(it.Anchor + inserted++, it.S, it.Paint);
        }
        else
        {
            foreach (var it in _removed) doc.RemoveStroke(it.S, it.Paint);
        }
    }

    private readonly List<Item> _removed = new();
}

/// <summary>
/// "把擦断的笔迹拆成独立对象"这一步的撤销记录：一条原笔迹 → 它的每一段各成一个对象。
///
/// 只在**用户选中了它**的时候才发生（见 <see cref="InkDocument.SplitErasedSelection"/>）。
/// 平时像素橡皮只往区间表里加区间，不拆——那样自交不变深、对象数不涨、身份也不变。
/// </summary>
internal sealed class SplitErasedAction : EditAction
{
    internal sealed class Item
    {
        /// <summary>原笔迹在列表里的下标（**拖拽前那一套坐标系**，见 InkDocument.EndErase）。</summary>
        public int Index;
        /// <summary>擦之前的那一条（整条进撤销栈，回退时原样回来）。</summary>
        public Stroke Original;
        /// <summary>它**原本**的擦除区间表（老存档里可能就有区间；回退时要一并还原）。</summary>
        public List<(float a, float b)> Before = new();
        /// <summary>擦剩下的几段，各自是独立对象。**空 = 整条被擦没了**。</summary>
        public readonly List<Stroke> Parts = new();
    }

    public readonly List<Item> Items = new();

    /// <summary>
    /// 这一次真正变化的那一块（画布坐标）。给了就用它当脏区，不给就退回"动过的对象的
    /// 包围盒并集"（保守但很粗，见 EraseIntervalsAction 的注释）。
    /// </summary>
    public RectF Paint = RectF.Empty;

    public override int HeldStrokes
    {
        get { int n = 0; foreach (var it in Items) n += 1 + it.Parts.Count; return n; }
    }

    public override RectF AffectedBefore => Paint.IsEmpty ? EditRegion.Of(Items.Select(it => it.Original)) : Paint;
    public override RectF AffectedAfter => Paint.IsEmpty ? EditRegion.Of(Items.SelectMany(it => it.Parts)) : Paint;

    public override void Undo(InkDocument doc) => Apply(doc, restored: true);
    public override void Redo(InkDocument doc) => Apply(doc, restored: false);

    private void Apply(InkDocument doc, bool restored)
    {
        // 先把本批涉及的都拿出来（按引用删，不看下标）。
        foreach (var it in Items)
        {
            doc.RemoveStroke(it.Original);
            for (int i = 0; i < it.Parts.Count; i++) doc.RemoveStroke(it.Parts[i]);
        }

        // 再按下标升序放回去。插入点 = 原下标 - 已经处理过的条数 + 前面已经放回去的笔画数
        // （登记时用的是同一套下标：拆分那一步是**按下标降序**逐条处理的，前面的处理不会
        // 动到后面还没处理的下标）。
        var order = Items.OrderBy(it => it.Index).ToList();
        int handled = 0, placed = 0;
        foreach (var it in order)
        {
            int pos = it.Index - handled + placed;
            if (restored)
            {
                doc.InsertStroke(pos, it.Original);
                // 老存档里的区间要跟着还原（新擦的笔迹 Before 是空的）。
                doc.SetErased(it.Original, it.Before, Paint.IsEmpty ? null : Paint);
                placed += 1;
            }
            else
            {
                for (int i = 0; i < it.Parts.Count; i++) doc.InsertStroke(pos + i, it.Parts[i]);
                placed += it.Parts.Count;
            }
            handled++;
        }
    }
}

internal sealed class ClearAction : EditAction
{
    public readonly List<Stroke> Removed = new();
    public override int HeldStrokes => Removed.Count;

    /// <summary>
    /// 撤销"清空"：**按原位置顺序插回去**（不再是 AppendStroke 堆到最上层）。
    ///
    /// 为什么（2026-10-04 对照上游后改）：`AppendStroke` 会把整批放到最上层，
    /// 如果清空之后又写过新笔画，撤销后旧墨压在它们的上面——半透明叠色和清空前
    /// 不一样，"撤销 = 回到原样"就不成立了。上游（Rnote 保留 render comp、
    /// MyPaint 用 COW 快照）都不改 z 序。插中间会让分块走"结构变了、整块重画"，
    /// 正确，代价有界（只碰这些笔画覆盖的块）。
    /// </summary>
    public override void Undo(InkDocument doc)
    {
        for (int i = 0; i < Removed.Count; i++) doc.InsertStroke(i, Removed[i]);
    }

    public override void Redo(InkDocument doc) { doc.ClearStrokes(); }
    public override RectF AffectedBefore => EditRegion.Of(Removed);
}

/// <summary>
/// 「清除全部墨迹」在**分页文档**（PPT）里的那一步：把除 0 号页（桌面/板书）以外的
/// **所有页**一次清掉，**一步撤销**能整份回来。
///
/// 为什么单独一个动作：撤销栈本来就是**按页**的（每个页槽一份 `Undo`），
/// 而"一份演示文稿的所有页"跨多个页槽——只能自己记住每一页的原内容，
/// 撤销时逐页装回去（走动 <see cref="InkDocument.LoadPageContent"/>）。
///
/// 2026-10-14 定的是“可撤销”；2026-10-25 又把入口拆开：
/// **只有翻页条菜单**还走这个整份清空；橡皮带里的「清空墨迹」只清当前页
/// （见 <see cref="InkDocument.ClearRect"/>），两者都必须可撤销。
/// </summary>
internal sealed class ClearSlidesAction : EditAction
{
    /// <summary>页号 → 被清掉的（原顺序）对象表。</summary>
    public readonly Dictionary<int, List<Stroke>> Removed = new();

    public override int HeldStrokes
    {
        get { int n = 0; foreach (var l in Removed.Values) n += l.Count; return n; }
    }

    /// <summary>脏区自己管：走的是"每一页"，逐页由 LoadPageContent / InvalidateAll 负责。</summary>
    public override bool SelfManagesDirty => true;

    public override void Undo(InkDocument doc)
    {
        foreach (var kv in Removed) doc.LoadPageContent(kv.Key, kv.Value, 0);
        doc.InvalidateAll();
    }

    public override void Redo(InkDocument doc)
    {
        foreach (var key in Removed.Keys) doc.LoadPageContent(key, new List<Stroke>(), 0);
        doc.InvalidateAll();
    }
}

/// <summary>
/// 对一组对象施加同一个变换。移动 / 缩放 / 旋转 / 镜像**都是它**，不是四套代码。
///
/// 只改矩阵、不碰几何，所以：
///   · 代价是 O(对象数)，**与每一笔有多少个点无关**；
///   · 撤销就是乘逆矩阵；
///   · 几何缓存完全不用失效（缓存的是局部坐标下的几何）。
///
/// 逆矩阵现算而不存一份：省内存，而且"改变换"本来就是可逆运算，不需要额外状态。
/// </summary>
/// <summary>
/// 给一批对象改**一个属性**（颜色 / 粗细 / 锁定）。三条共用一个动作：
/// 都是"记下旧值 → 改 → 撤销时写回"，差别只在写哪个字段。
///
/// 脏区按"改前 ∪ 改后"取并集（粗细变了墨会往外长一圈），和 TransformObjectsAction
/// 同一个模式；改完置 StructureChangedSinceRender——内容层的像素真的变了，
/// 不能走"只补画新笔画"那条快路径。
/// </summary>
internal sealed class SetStrokePropAction : EditAction
{
    public enum Prop { Color, Width, Lock, Dash, Grid }

    private readonly Stroke[] _targets;
    private readonly Prop _prop;
    private readonly Color4[] _oldColor;
    private readonly Color4[] _newColor;      // 每条各自的"新颜色"（荧光笔要转半透明，见下）
    /// <summary>改色前的逐行墨色（识别到文本框）；手动改色 = 覆盖逐行原色，撤销时还原。</summary>
    private readonly List<Color4>[] _oldLineColors;
    private readonly List<TextBoxColorSpan>[] _oldColorSpans;
    private readonly float[] _oldWidth;
    private readonly bool[] _oldLock;
    private readonly bool[] _oldGrid;
    private readonly StrokeDash[] _oldDash;
    private float _width;                     // 拖动中会被 RetargetWidth 改（8.2.0）
    private readonly bool _lock;
    private readonly bool _grid;
    private readonly StrokeDash _dash;
    private readonly RectF _before;

    /// <summary>
    /// 改颜色。**新颜色按条给**（不是统一一个值）：荧光笔要保留半透明
    /// （`InkPalette.ToHighlighter`），普通墨迹用不透明的基色——同一批里两种笔混着选时，
    /// 一个色值套不下去。
    /// </summary>
    public SetStrokePropAction(IReadOnlyList<Stroke> targets, Color4[] newColors)
        : this(targets)
    {
        _prop = Prop.Color;
        _oldColor = new Color4[_targets.Length];
        _newColor = new Color4[_targets.Length];
        _oldLineColors = new List<Color4>[_targets.Length];
        _oldColorSpans = new List<TextBoxColorSpan>[_targets.Length];
        for (int i = 0; i < _targets.Length; i++)
        {
            _oldColor[i] = _targets[i].Color;
            _newColor[i] = i < newColors.Length ? newColors[i] : newColors[^1];
            if (_targets[i].TextBox is { Role: TextBoxRole.Normal } box)
            {
                _oldLineColors[i] = new List<Color4>(box.LineColors);
                _oldColorSpans[i] = new List<TextBoxColorSpan>(box.ColorSpans);
            }
        }
    }

    public SetStrokePropAction(IReadOnlyList<Stroke> targets, float width)
        : this(targets) { _prop = Prop.Width; _width = width; _oldWidth = new float[_targets.Length];
                          for (int i = 0; i < _targets.Length; i++) _oldWidth[i] = _targets[i].Width; }

    public SetStrokePropAction(IReadOnlyList<Stroke> targets, bool locked)
        : this(targets) { _prop = Prop.Lock; _lock = locked; _oldLock = new bool[_targets.Length];
                          for (int i = 0; i < _targets.Length; i++) _oldLock[i] = _targets[i].Locked; }

    /// <summary>
    /// 改线型（<see cref="StrokeDash"/>）。
    /// **按条记旧值**：一批里可能实线/虚线混着选，撤销时要各自回到各自的原样。
    /// </summary>
    public SetStrokePropAction(IReadOnlyList<Stroke> targets, StrokeDash dash)
        : this(targets) { _prop = Prop.Dash; _dash = dash; _oldDash = new StrokeDash[_targets.Length];
                          for (int i = 0; i < _targets.Length; i++) _oldDash[i] = _targets[i].Dash; }

    /// <summary>
    /// 改**坐标系网格**开关（见 <see cref="Stroke.Grid"/>）。
    ///
    /// **为什么要多传一个 <paramref name="tag"/>**：C# 的重载只看参数类型，
    /// 而"锁定"那条也是 `(targets, bool)`——两个语义撞在同一个签名上，编译器分不出来。
    /// 传一个哑参数逼调用方把意图写清楚，免得"点了一下网格，结果对象被锁上了"。
    /// </summary>
    public SetStrokePropAction(IReadOnlyList<Stroke> targets, bool grid, Prop tag)
        : this(targets) { _prop = tag; _grid = grid; _oldGrid = new bool[_targets.Length];
                          for (int i = 0; i < _targets.Length; i++) _oldGrid[i] = _targets[i].Grid; }

    private SetStrokePropAction(IReadOnlyList<Stroke> targets)
    {
        _targets = new Stroke[targets.Count];
        for (int i = 0; i < targets.Count; i++) _targets[i] = targets[i];
        _before = EditRegion.Of(_targets);
    }

    public override RectF AffectedBefore => _before;
    public override RectF AffectedAfter => EditRegion.Of(_targets);

    /// <summary>这一批里有几个对象（控制台留痕 / 自检用）。</summary>
    public int TargetCount => _targets.Length;

    /// <summary>
    /// **拖动中更新目标粗细**（8.2.0 面板滑条：同一个动作反复 `Redo`、松手才提交——
    /// 「一次拖拽 = 一步撤销」）。用同一个动作对象，才能保证撤销回到**按下那一刻**的值。
    /// </summary>
    public void RetargetWidth(float width) => _width = width;

    /// <summary>
    /// **拖动中更新目标颜色**（自定义取色板用，同 <see cref="RetargetWidth"/> 那一套）。
    /// **按条重算**：荧光笔要保留半透明（见 `InkPalette.ForStroke`），不能一个色值套下去。
    /// </summary>
    public void RetargetColor(Color4 baseColor)
    {
        for (int i = 0; i < _targets.Length; i++)
            _newColor[i] = InkPalette.ForStroke(baseColor, _targets[i]);
    }

    /// <summary>
    /// 这个动作**真的会改变什么吗**（拖拽松手时用它决定要不要进撤销栈：
    /// 按下去没动、或者选的就是同一个值，不该留一步空撤销）。
    /// </summary>
    public bool HasChange
    {
        get
        {
            switch (_prop)
            {
                case Prop.Width:
                    foreach (float old in _oldWidth)
                        if (MathF.Abs(old - _width) > 0.001f) return true;
                    return false;
                case Prop.Color:
                    for (int i = 0; i < _targets.Length; i++)
                        if (!_oldColor[i].Equals(_newColor[i])) return true;
                    return false;
                default:
                    return true;
            }
        }
    }

    public override void Redo(InkDocument doc) => Apply(doc, old: false);
    public override void Undo(InkDocument doc) => Apply(doc, old: true);

    private void Apply(InkDocument doc, bool old)
    {
        for (int i = 0; i < _targets.Length; i++)
        {
            var s = _targets[i];
            doc.Dirty.Add(s.PaddedBounds);                 // 旧样子要擦
            switch (_prop)
            {
                case Prop.Color:
                    s.Color = old ? _oldColor[i] : _newColor[i];
                    // 普通文本框：公式是位图，改色必须重排重烘；文字本来就跟 s.Color 走。
                    if (s.TextBox is { Role: TextBoxRole.Normal } box)
                    {
                        box.Ink = s.Color;
                        // 手动改色覆盖逐行/逐字原色；撤销时把识别结果的红/蓝行还原。
                        box.LineColors.Clear();
                        box.ColorSpans.Clear();
                        if (old && _oldLineColors?[i] is { } saved)
                            box.LineColors.AddRange(saved);
                        if (old && _oldColorSpans?[i] is { } savedSpans)
                            box.ColorSpans.AddRange(savedSpans);
                        box.InvalidateLayout();
                        s.SyncTextBoxBounds();
                        doc.RefreshStrokeGrid(s);
                    }
                    break;
                case Prop.Width: s.Width = old ? _oldWidth[i] : _width; break;
                case Prop.Lock:  s.Locked = old ? _oldLock[i] : _lock; break;
                case Prop.Dash:  s.Dash = old ? _oldDash[i] : _dash; break;
                case Prop.Grid:  s.Grid = old ? _oldGrid[i] : _grid; break;
            }
            // 颜色/粗细会改墨迹范围（半宽），必须让 InkBounds 的缓存失效；
            // **网格也会**：它改的是形状本身（多画一堆线），几何得重建；
            // 锁定不改外观、线型也不改形状（只改"怎么描这条边"），这两样不用重算。
            if (_prop is Prop.Color or Prop.Width or Prop.Grid) s.InvalidateMetrics();
            doc.Dirty.Add(s.PaddedBounds);                 // 新样子要画
        }
        doc.StructureChangedSinceRender = true;
        doc.Version++;
    }
}

/// <summary>
/// 层级：把选中的这一批整体移到**最上**（置顶）或**最下**（置底），内部相对顺序不变。
/// 只做这两个动作，不做"上移/下移一格"（见 调研-选中框-反馈-导出-层级-属性.md 第三节）。
/// 撤销 = 按原下标插回去。
/// </summary>
/// <summary>
/// 图片美化：把一条图片对象换成/换回另一份 <see cref="ImageData"/>。
/// 旧图仍留在撤销栈里（撤销能回原图）；非活动那份只释放 D2D 位图，Bgra 还留着。
/// </summary>
internal sealed class ReplaceImageAction : EditAction
{
    private readonly Stroke _stroke;
    private readonly ImageData _old;
    private readonly ImageData _new;

    public ReplaceImageAction(Stroke stroke, ImageData oldImage, ImageData newImage)
    {
        _stroke = stroke;
        _old = oldImage;
        _new = newImage;
    }

    public override int HeldStrokes => 1;
    public override RectF AffectedBefore => _stroke.PaddedBounds;
    public override RectF AffectedAfter => _stroke.PaddedBounds;

    public override void Undo(InkDocument doc) => Apply(doc, _old, _new);
    public override void Redo(InkDocument doc) => Apply(doc, _new, _old);

    private void Apply(InkDocument doc, ImageData image, ImageData release)
    {
        doc.Dirty.Add(_stroke.PaddedBounds);
        _stroke.Image = image;
        release?.Release();
    }
}

internal sealed class ReorderStrokesAction : EditAction
{
    private readonly Stroke[] _targets;
    private readonly bool _toFront;
    private readonly List<(int index, Stroke s)> _old = new();
    private readonly RectF _bounds;

    public ReorderStrokesAction(IReadOnlyList<Stroke> targets, bool toFront)
    {
        _toFront = toFront;
        _targets = new Stroke[targets.Count];
        for (int i = 0; i < targets.Count; i++) _targets[i] = targets[i];
        _bounds = EditRegion.Of(_targets);
    }

    public override RectF AffectedBefore => _bounds;
    public override RectF AffectedAfter => _bounds;

    public override void Redo(InkDocument doc)
    {
        _old.Clear();
        foreach (var s in _targets) _old.Add((doc.Strokes.IndexOf(s), s));
        _old.Sort((a, b) => a.index.CompareTo(b.index));

        foreach (var it in _old) doc.Strokes.Remove(it.s);
        if (_toFront) { foreach (var it in _old) doc.Strokes.Add(it.s); }
        else { for (int i = _old.Count - 1; i >= 0; i--) doc.Strokes.Insert(0, _old[i].s); }
        Touch(doc);
    }

    public override void Undo(InkDocument doc)
    {
        foreach (var it in _old) doc.Strokes.Remove(it.s);
        foreach (var it in _old)                       // 从小到大插，下标才不会互相挤
            doc.Strokes.Insert(Math.Min(it.index, doc.Strokes.Count), it.s);
        Touch(doc);
    }

    private void Touch(InkDocument doc)
    {
        // 顺序变了：内容层"只差几条新笔画"的前提不成立，碰到的块要整块重画。
        doc.StructureChangedSinceRender = true;
        doc.Version++;
        doc.Dirty.Add(_bounds);                        // 重叠的那些像素才可能变
    }
}

internal sealed class TransformObjectsAction : EditAction
{
    private readonly Stroke[] _targets;
    /// <summary>累计增量。2026-10-05 起**可变**：连续微调会话把新一步叠上去（见 TryAppendDelta），
    /// 于是"按住方向键 / 连按缩放"只留一条撤销记录。</summary>
    private Matrix3x2 _delta;
    private readonly RectF _before;
    /// <summary>最近一次落到文档上的版本号（见 TryAppendDelta）。</summary>
    private int _lastVersion;

    public TransformObjectsAction(IReadOnlyList<Stroke> targets, Matrix3x2 delta)
    {
        _targets = new Stroke[targets.Count];
        for (int i = 0; i < targets.Count; i++) _targets[i] = targets[i];
        _delta = delta;
        _before = EditRegion.Of(_targets);
    }

    public override RectF AffectedBefore => _before;
    public override RectF AffectedAfter => EditRegion.Of(_targets);

    public override void Redo(InkDocument doc)
    {
        Shift(doc, _delta);
        _lastVersion = doc.Version;
    }

    public override void Undo(InkDocument doc)
    {
        // 退化矩阵（比如缩放成 0）不可逆，那就什么都不做，别把对象搞成 NaN。
        if (!Matrix3x2.Invert(_delta, out var inv)) return;
        Shift(doc, inv);
    }

    private void Shift(InkDocument doc, in Matrix3x2 m)
    {
        foreach (var s in _targets) doc.ApplyTransformCore(s, m);
        doc.Version++;
    }

    /// <summary>会话里的目标还是不是这一批（顺序不论；按引用比）。</summary>
    internal bool SameTargets(IReadOnlyList<Stroke> list)
    {
        if (list.Count != _targets.Length) return false;
        foreach (var t in _targets)
        {
            bool hit = false;
            for (int i = 0; i < list.Count; i++)
                if (ReferenceEquals(list[i], t)) { hit = true; break; }
            if (!hit) return false;
        }
        return true;
    }

    /// <summary>
    /// **连续微调会话**：把新一步的增量叠在已有动作后面（不新开撤销记录）。
    /// 返回 false = 这中间文档被别的动作改过（版本号对不上），调用方应当另开一条——
    /// 否则"撤销这一条"会把中间那些改动一起算进去，数学上就不对了。
    /// </summary>
    internal bool TryAppendDelta(InkDocument doc, in Matrix3x2 m)
    {
        if (doc.Version != _lastVersion) return false;
        Shift(doc, m);
        _delta = _delta * m;              // 行向量约定：先老增量、后新增量
        _lastVersion = doc.Version;
        // 这条动作**没有**走 Commit（不是新记录），脏区得自己加；口径和 Commit 一致。
        doc.Dirty.Add(AffectedUnion);
        return true;
    }
}

/// <summary>
/// **改几何**：把一条图形的控制点整批换掉（这一轮只服务"拖直线 / 箭头的端点"）。
///
/// 和 <see cref="TransformObjectsAction"/> 是**两条不许混的路**（见 硬约束）：
///   · 那边只改 `Transform` 矩阵，几何一个点都不动 → GPU 几何缓存不用失效；
///   · 这边改的是几何本身 → `Revision` 跟着变，Direct2D 几何缓存**必须**重建，
///     空间索引也要重摆（端点挪走了，它占的格子变了）。
///
/// 三个实现上的要点（都在 计划-图形工具.md 8.1）：
///   ① 拖动期不碰模型，只有**松手**才构造并应用这条动作 → 一次拖拽 = 一步撤销；
///   ② 脏区加"旧位、新位**各一个**矩形"，不用并集（见 SelfManagesDirty 的注释）；
///   ③ 端点存的是**局部坐标**，所以外面提交之前要先过 Transform⁻¹（见 Selection.ToLocalPoint）。
/// </summary>
internal sealed class GlyphEraseAction : EditAction
{
    private readonly Stroke _target;
    private readonly List<InkPoint> _oldPoints;
    private readonly List<InkPoint> _newPoints;
    private readonly RectF _before;
    private readonly RectF _after;

    public override bool SelfManagesDirty => true;

    public GlyphEraseAction(Stroke target, IReadOnlyList<InkPoint> newPoints)
    {
        _target = target;
        _oldPoints = new List<InkPoint>(target.Points);
        _newPoints = new List<InkPoint>(newPoints ?? Array.Empty<InkPoint>());
        _before = target.PaddedBounds;
        var after = RectF.Empty;
        foreach (var p in _newPoints) after.Add(p.X, p.Y);
        _after = after.IsEmpty ? _before : after.Inflate(2f);
    }

    public override RectF AffectedBefore => _before;
    public override RectF AffectedAfter => _after;

    public override void Undo(InkDocument doc) => Apply(doc, _oldPoints);
    public override void Redo(InkDocument doc) => Apply(doc, _newPoints);

    private void Apply(InkDocument doc, List<InkPoint> pts)
    {
        doc.ApplyGlyphPoints(_target, pts);
        doc.Dirty.Add(_before);
        doc.Dirty.Add(_after);
    }
}

internal sealed class SetStrokeGeometryAction : EditAction
{
    private readonly Stroke _target;
    private readonly Vector2[] _newPoints;
    private readonly Vector2[] _oldPoints;
    /// <summary>动点 P 的参数（旧 / 新：椭圆参数角 / 双曲线 t / 抛物线 u）。`null` = 这次改几何与它无关。</summary>
    private readonly float? _oldFocusU;
    private readonly float? _newFocusU;
    /// <summary>双曲线 P 所在支（旧 / 新）。`null` = 这次不改支位（非双曲线或不是拖 P）。</summary>
    private readonly int? _oldFocusBranch;
    private readonly int? _newFocusBranch;
    /// <summary>坐标系网格的格距（旧 / 新）。`null` = 这次改几何与它无关（见构造函数的注释）。</summary>
    private readonly float? _oldGridStep;
    private readonly float? _newGridStep;
    /// <summary>初等函数参数 FuncParam（旧 / 新）：`null` = 这次不改它；旧值可以是 NaN（默认档）。</summary>
    private readonly float? _oldFuncParam;
    private readonly float? _newFuncParam;
    /// <summary>初等函数常驻动点参数 FuncPointU（旧 / 新）：`null` = 这次不改它；旧值可以是 NaN。</summary>
    private readonly float? _oldFuncPointU;
    private readonly float? _newFuncPointU;
    /// <summary>初等函数局部单位格距锁定值 FuncUnitLocal（旧 / 新）：`null` = 这次不改它；旧值可以是 NaN（自动档）。</summary>
    private readonly float? _oldFuncUnit;
    private readonly float? _newFuncUnit;
    private readonly float? _oldFuncParamB;
    private readonly float? _newFuncParamB;
    private readonly float? _oldFuncParamC;
    private readonly float? _newFuncParamC;
    /// <summary>正弦型纵向平移 B（FuncParamD，旧 / 新）：`null` = 这次不改它。</summary>
    private readonly float? _oldFuncParamD;
    private readonly float? _newFuncParamD;
    private readonly float? _oldFuncIntervalA;
    private readonly float? _newFuncIntervalA;
    private readonly float? _oldFuncIntervalB;
    private readonly float? _newFuncIntervalB;
    /// <summary>三角函数坐标系正 x 轴延展量 TrigAxesExtendX（旧 / 新）。`null` = 这次不改它。</summary>
    private readonly float? _oldTrigAxesExtendX;
    private readonly float? _newTrigAxesExtendX;
    /// <summary>初等函数负 x / 负 y 轴半宽半高（旧 / 新）。`null` = 这次不改它。</summary>
    private readonly float? _oldFuncNegHalfX;
    private readonly float? _newFuncNegHalfX;
    private readonly float? _oldFuncNegHalfY;
    private readonly float? _newFuncNegHalfY;
    /// <summary>通用动切线切点横坐标 FuncTangentX（旧 / 新）。`null` = 这次不改它。</summary>
    private readonly float? _oldFuncTangentX;
    private readonly float? _newFuncTangentX;
    /// <summary>M4 水平穿线高度 CustomFuncScanY（旧 / 新，NaN = 默认）。`null` = 这次不改它。</summary>
    private readonly float? _oldFuncScanY;
    private readonly float? _newFuncScanY;
    private readonly RectF _before;
    private readonly RectF _after;
    private readonly bool _pilot;

    /// <summary>脏区自己管：要两个矩形，不要并集（见 EditAction.SelfManagesDirty）。</summary>
    public override bool SelfManagesDirty => true;

    /// <param name="newFocusU">
    /// 拖**焦点三角形的顶点 P** 时那个新的参数角；别的改几何动作传 `null`（默认）。
    /// **为什么用可空的 float、不拿 `NaN` 当"没有"**：`NaN` 本身是 P 的一个**合法值**
    ///（= "还没拖过、按短半轴那一端自动摆"），两种含义挤在一个数里，
    /// 撤销那一路就会把"该恢复成 NaN"误判成"这次不关它的事"——
    /// 表现是"拖完 P 按撤销，椭圆回去了、P 还停在新位置"（自检当场抓到过）。
    /// </param>
    /// <param name="newGridStep">
    /// 拖**坐标系的格距手柄**时那个新的格距（局部坐标）；别的改几何动作传 `null`（默认）。
    /// 理由和 P 一模一样：**`0` 是格距的一个合法值**（= 自动，见 <see cref="Stroke.AxisGridStep"/>），
    /// 拿它当"没有"就会"撤销回不到自动那一档"。
    /// </param>
    /// <param name="newFuncUnit">
    /// 拖**初等函数 X/Y 视野范围手柄**时锁定的单位格距（局部坐标）；别的改几何动作传 `null`。
    /// 和 P / 格距同一个道理：**`NaN` 是合法旧值**（= 自动），所以"带没带"只能看可空。
    /// </param>
    public SetStrokeGeometryAction(Stroke target, IReadOnlyList<Vector2> newPoints,
                                   float? newFocusU = null, float? newGridStep = null,
                                   int? newFocusBranch = null, float? newFuncParam = null,
                                   float? newFuncPointU = null, float? newFuncUnit = null,
                                   float? newFuncParamB = null, float? newFuncParamC = null,
                                   float? newFuncIntervalA = null, float? newFuncIntervalB = null,
                                   float? newTrigAxesExtendX = null,
                                   float? newFuncNegHalfX = null, float? newFuncNegHalfY = null,
                                   float? newFuncParamD = null, float? newFuncTangentX = null,
                                   float? newFuncScanY = null)
    {
        _target = target;
        _newPoints = new Vector2[newPoints.Count];
        for (int i = 0; i < newPoints.Count; i++) _newPoints[i] = newPoints[i];
        _oldPoints = LocalPoints(target);
        _newFocusU = newFocusU;
        // 旧值**永远要记**（哪怕是个 NaN）：撤销时要原样写回去。
        _oldFocusU = newFocusU.HasValue
            ? (target.Kind == StrokeKind.Hyperbola ? target.HyperbolaFocusPointU
               : target.Kind == StrokeKind.Parabola ? target.ParabolaPointU
               : target.FocusPointU)
            : null;
        _newGridStep = newGridStep;
        _oldGridStep = newGridStep.HasValue ? target.AxisGridStep : null;
        _newFocusBranch = newFocusBranch;
        _oldFocusBranch = newFocusBranch.HasValue && target.Kind == StrokeKind.Hyperbola
            ? target.HyperbolaFocusPointBranch : null;
        _newFuncParam = newFuncParam;
        _oldFuncParam = newFuncParam.HasValue ? target.FuncParam : null;
        _newFuncPointU = newFuncPointU;
        _oldFuncPointU = newFuncPointU.HasValue ? target.FuncPointU : null;
        _newFuncUnit = newFuncUnit;
        _oldFuncUnit = newFuncUnit.HasValue ? target.FuncUnitLocal : null;
        _newFuncParamB = newFuncParamB;
        _oldFuncParamB = newFuncParamB.HasValue ? target.FuncParamB : null;
        _newFuncParamC = newFuncParamC;
        _oldFuncParamC = newFuncParamC.HasValue ? target.FuncParamC : null;
        _newFuncParamD = newFuncParamD;
        _oldFuncParamD = newFuncParamD.HasValue ? target.FuncParamD : null;
        _newFuncIntervalA = newFuncIntervalA;
        _oldFuncIntervalA = newFuncIntervalA.HasValue ? target.FuncIntervalA : null;
        _newFuncIntervalB = newFuncIntervalB;
        _oldFuncIntervalB = newFuncIntervalB.HasValue ? target.FuncIntervalB : null;
        _newTrigAxesExtendX = newTrigAxesExtendX;
        _oldTrigAxesExtendX = newTrigAxesExtendX.HasValue ? target.TrigAxesExtendX : null;
        _newFuncNegHalfX = newFuncNegHalfX;
        _oldFuncNegHalfX = newFuncNegHalfX.HasValue ? target.FuncNegHalfX : null;
        _newFuncNegHalfY = newFuncNegHalfY;
        _oldFuncNegHalfY = newFuncNegHalfY.HasValue ? target.FuncNegHalfY : null;
        _newFuncTangentX = newFuncTangentX;
        _oldFuncTangentX = newFuncTangentX.HasValue ? target.FuncTangentX : null;
        _newFuncScanY = newFuncScanY;
        _oldFuncScanY = newFuncScanY.HasValue ? target.CustomFuncScanY : null;
        // **两个包围盒都在动手之前算**：改完之后旧位置就再也问不出来了。
        // 平行四边形的第四个顶点不在点表里，靠 kind 让它现推（脏区不能漏它）；
        // 曲线还要多传一个**朝向**（抛物线开哪个口 / 双曲线哪条是实轴）——
        // 朝向变了也是"改几何"，那条路同样要从这里拿框。
        // 试点圆锥曲线（焦点椭圆 / 双曲线 / 抛物线）：辅助几何（坐标系、焦点三角形、渐近线…
        // 会伸到主体框外面，坐标系轴长到 1.495a）也要进脏区，否则拖 a 手柄后轴只在新框内重画一截、
        // 外面残留旧轴的像——"轴不刷新、开关一次坐标轴才对"就是这么来的（2026-12-23 实机实测）。
        // 试点曲线 / 立体几何：对象自己的 PaddedBounds（含已开启的辅助几何）会随几何参数伸缩，
        // 旧位用对象的 PaddedBounds（含 AuxLocalBounds），新位在 Apply 里应用几何之后再取一次
        // PaddedBounds（那时才拿得到新尺寸下的辅助范围；立体拖半径 / 高度 / 截面高度同理）。
        _pilot = ConicAuxGeometry.IsPilotOrFunc(target) || Stroke.IsSolid2Kind(target.Kind)
                 || Stroke.IsPlaneGeom2Kind(target.Kind) || Stroke.IsUnitCircleKind(target.Kind);
        _before = _pilot ? target.PaddedBounds
                         : Stroke.PaddedBoundsOf(_oldPoints, target.Transform, target.Width, target.Kind, target.CurveAxis,
                                                 target.TrigPeriodsLocal);
        _after = Stroke.PaddedBoundsOf(_newPoints, target.Transform, target.Width, target.Kind, target.CurveAxis,
                                       target.TrigPeriodsLocal);
    }

    public override RectF AffectedBefore => _before;
    public override RectF AffectedAfter => _after;

    public override void Undo(InkDocument doc) => Apply(doc, _oldPoints, _oldFocusU, _oldGridStep, _oldFocusBranch,
                                                        _oldFuncParam, _oldFuncPointU, _oldFuncUnit,
                                                        _oldFuncParamB, _oldFuncParamC,
                                                        _oldFuncIntervalA, _oldFuncIntervalB, _oldTrigAxesExtendX,
                                                        _oldFuncNegHalfX, _oldFuncNegHalfY, _oldFuncParamD,
                                                        _oldFuncTangentX, _oldFuncScanY);
    public override void Redo(InkDocument doc) => Apply(doc, _newPoints, _newFocusU, _newGridStep, _newFocusBranch,
                                                        _newFuncParam, _newFuncPointU, _newFuncUnit,
                                                        _newFuncParamB, _newFuncParamC,
                                                        _newFuncIntervalA, _newFuncIntervalB, _newTrigAxesExtendX,
                                                        _newFuncNegHalfX, _newFuncNegHalfY, _newFuncParamD,
                                                        _newFuncTangentX, _newFuncScanY);

    private void Apply(InkDocument doc, Vector2[] pts, float? focusU, float? gridStep, int? focusBranch,
                       float? funcParam, float? funcPointU, float? funcUnit,
                       float? funcParamB, float? funcParamC,
                       float? funcIntervalA, float? funcIntervalB, float? trigAxesExtendX,
                       float? funcNegHalfX, float? funcNegHalfY, float? funcParamD, float? funcTangentX,
                       float? funcScanY)
    {
        doc.ApplyGeometryCore(_target, pts);
        // 立体对象：首次改动前把旧 .inkb 的历史噪音位归零并打上 schema 标记（复用 FuncShowAreaRect 位），
        // 与面板动作同一条口径；新对象 / 已打标对象是幂等 no-op。
        if (Stroke.IsSolid2Kind(_target.Kind)) _target.PrepareSolid2Edit();
        if (Stroke.IsPlaneGeom2Kind(_target.Kind)) _target.PreparePlaneGeom2Edit();
        // P 的位置：这一拖带了它就写它（**该是 NaN 就写 NaN**，见构造函数的注释）；没带就一个字不动。
        // **框不用重算**：P 在椭圆上、两个焦点在椭圆里，所以"P 动"不会把紧框撑出去
        // （`_before` / `_after` 那份已然覆盖了整条椭圆）。
        if (focusU.HasValue)
        {
            if (_target.Kind == StrokeKind.Hyperbola) _target.SetHyperbolaFocusPointU(focusU.Value);
            else if (_target.Kind == StrokeKind.Parabola) _target.SetParabolaPointU(focusU.Value);
            else _target.SetConicEllipsePointAngle(focusU.Value);
        }
        if (focusBranch.HasValue && _target.Kind == StrokeKind.Hyperbola)
            _target.SetHyperbolaFocusPointBranch(focusBranch.Value);
        // 格距：同一个套路（`0` = 自动，是个合法值，所以"带没带"只能看可空）。
        // **框也不用重算**：网格线一律夹在外框里（见 AxisGridSegments），格距再大也撑不出框。
        if (gridStep.HasValue) _target.AxisGridStep = gridStep.Value;
        // 初等函数：参数 / 常驻动点参数同样按"带没带"写回（旧值可以是 NaN，所以判 HasValue）。
        if (funcParam.HasValue) _target.SetFuncParam(funcParam.Value);
        if (funcPointU.HasValue) _target.SetFuncPointU(funcPointU.Value);
        if (funcUnit.HasValue) _target.SetFuncUnitLocal(funcUnit.Value);
        if (funcParamB.HasValue) _target.SetFuncParamB(funcParamB.Value);
        if (funcParamC.HasValue) _target.SetFuncParamC(funcParamC.Value);
        if (funcParamD.HasValue) _target.SetFuncParamD(funcParamD.Value);
        if (funcIntervalA.HasValue || funcIntervalB.HasValue)
        {
            float a = funcIntervalA.HasValue ? funcIntervalA.Value : _target.FuncIntervalA;
            float b = funcIntervalB.HasValue ? funcIntervalB.Value : _target.FuncIntervalB;
            _target.SetFuncInterval(a, b);
        }
        if (trigAxesExtendX.HasValue) _target.SetTrigAxesExtendX(trigAxesExtendX.Value);
        if (funcNegHalfX.HasValue || funcNegHalfY.HasValue)
        {
            float nx = funcNegHalfX ?? _target.FuncNegHalfX;
            float ny = funcNegHalfY ?? _target.FuncNegHalfY;
            _target.SetFuncNegHalf(nx, ny);
        }
        if (funcTangentX.HasValue) _target.SetFuncTangentX(funcTangentX.Value);
        if (funcScanY.HasValue) _target.SetCustomFuncScanY(funcScanY.Value);
        // 辅助范围 / 负半宽可能扩大 PaddedBounds，空间索引必须按最终范围重摆，
        // 否则延伸后的 x 轴 / 曲线在分块查询里查不到（表现为右半截被裁断）。
        doc.RefreshStrokeGrid(_target);
        doc.Dirty.Add(_before);                 // 旧位要擦
        // 试点圆锥曲线：几何已应用，此刻的 PaddedBounds 才含"新尺寸下的辅助几何"。
        doc.Dirty.Add(_pilot ? _target.PaddedBounds : _after);   // 新位要画（**分开两个矩形**，见类注释 ②）
    }

    /// <summary>把对象当前的控制点抄成局部坐标数组（撤销要原样放回去）。</summary>
    private static Vector2[] LocalPoints(Stroke s)
    {
        var pts = new Vector2[s.Points.Count];
        for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(s.Points[i].X, s.Points[i].Y);
        return pts;
    }
}

// ---------------------------------------------------------------------------

/// <summary>
/// 交互矢量图参数拖动（一次拖动 = 一步撤销）。只改 <see cref="Stroke.Figure"/> 的
/// 参数默认值，不碰曲线采样/点坐标；Undo/Redo 用旧/新 JSON 整份换回。
/// </summary>
internal sealed class SetFigureParamsAction : EditAction
{
    private readonly Stroke _target;
    private readonly string _oldJson;
    private readonly string _newJson;
    private readonly RectF _bounds;

    public override bool SelfManagesDirty => true;

    public SetFigureParamsAction(Stroke target, string oldJson, string newJson)
    {
        _target = target;
        _oldJson = oldJson ?? "";
        _newJson = newJson ?? "";
        _bounds = target.PaddedBounds;
    }

    public override void Undo(InkDocument doc) => Apply(doc, _oldJson);
    public override void Redo(InkDocument doc) => Apply(doc, _newJson);

    private void Apply(InkDocument doc, string json)
    {
        _target.Figure = PlotSpecJson.Read(json);
        _target.InvalidateMetrics();
        doc.Dirty.Add(_bounds);
        doc.StructureChangedSinceRender = true;
        doc.Version++;
    }
}

// ---------------------------------------------------------------------------

/// <summary>
/// 自定义函数「编辑公式」动作：替换 <see cref="Stroke.CustomFuncExpr"/> 并抬 Revision（几何缓存失效），
/// 一步撤销 / 重做（Ctrl+Z 回旧公式）。
/// </summary>
internal sealed class SetCustomFuncExprAction : EditAction
{
    private readonly Stroke _target;
    private readonly string _oldExpr, _newExpr;
    private readonly RectF _before;

    public override bool SelfManagesDirty => true;

    public bool HasChange => !string.Equals(_oldExpr, _newExpr, StringComparison.Ordinal);

    public SetCustomFuncExprAction(Stroke target, string newExpr)
    {
        _target = target;
        _oldExpr = Clean(target?.CustomFuncExpr);
        _newExpr = Clean(newExpr);
        _before = target != null ? target.PaddedBounds : RectF.Empty;
    }

    private static string Clean(string expr)
        => string.IsNullOrWhiteSpace(expr) ? ElemFuncCustom.DefaultExpression : expr.Trim();

    public override RectF AffectedBefore => _before;
    public override RectF AffectedAfter => _target != null ? _target.PaddedBounds : RectF.Empty;

    public override void Undo(InkDocument doc) => Apply(doc, _oldExpr);
    public override void Redo(InkDocument doc) => Apply(doc, _newExpr);

    private void Apply(InkDocument doc, string expr)
    {
        if (_target == null) return;
        doc.Dirty.Add(_target.PaddedBounds);
        _target.SetCustomFuncExpr(expr);
        doc.RefreshStrokeGrid(_target);
        doc.Dirty.Add(_target.PaddedBounds);
        doc.StructureChangedSinceRender = true;
        doc.Version++;
    }
}

// ---------------------------------------------------------------------------

/// <summary>
/// M3 含参自定义函数「参数 a / 量程」动作：记录旧/新 <see cref="Stroke.CustomFuncParamA"/> 与
/// <see cref="Stroke.CustomFuncParamRange"/>，一步撤销 / 重做。拖动结束时只提交一条。
/// </summary>
internal sealed class SetCustomFuncParamAction : EditAction
{
    private readonly Stroke _target;
    private readonly float _oldA, _newA, _oldRange, _newRange;
    private readonly RectF _before;

    public override bool SelfManagesDirty => true;

    public bool HasChange => _oldA != _newA || _oldRange != _newRange;

    public SetCustomFuncParamAction(Stroke target, float newA, float newRange)
        : this(target,
               target != null ? target.CustomFuncParamA : ElemFuncCustom.DefaultParamA,
               target != null ? target.CustomFuncParamRange : ElemFuncCustom.DefaultParamRange,
               newA, newRange)
    {
    }

    public SetCustomFuncParamAction(Stroke target, float oldA, float oldRange,
        float newA, float newRange)
    {
        _target = target;
        _oldRange = ElemFuncCustom.NormalizeParamRange(oldRange);
        _newRange = ElemFuncCustom.NormalizeParamRange(newRange);
        _oldA = Clean(oldA, _oldRange);
        _newA = Clean(newA, _newRange);
        _before = target != null ? target.PaddedBounds : RectF.Empty;
    }

    private static float Clean(float a, float range)
        => float.IsFinite(a) ? Math.Clamp(a, -range, range) : ElemFuncCustom.DefaultParamA;

    public override RectF AffectedBefore => _before;
    public override RectF AffectedAfter => _target != null ? _target.PaddedBounds : RectF.Empty;

    public override void Undo(InkDocument doc) => Apply(doc, _oldA, _oldRange);
    public override void Redo(InkDocument doc) => Apply(doc, _newA, _newRange);

    private void Apply(InkDocument doc, float a, float range)
    {
        if (_target == null) return;
        doc.Dirty.Add(_target.PaddedBounds);
        _target.SetCustomFuncParam(a, range);
        doc.RefreshStrokeGrid(_target);
        doc.Dirty.Add(_target.PaddedBounds);
        doc.StructureChangedSinceRender = true;
        doc.Version++;
    }
}

// ---------------------------------------------------------------------------

/// <summary>
/// 阶段 2：通用「图像变换」一步撤销动作（平移 h/k、伸缩 ω/A、翻折对称 mask、原图虚线 ghost）。
/// 只改 Stroke 上的变换字段并抬 Revision 让几何 / 采样缓存失效；所有变换按钮与一键复位共用。
/// </summary>
internal sealed class SetFuncTransformAction : EditAction
{
    private readonly Stroke _target;
    private readonly FuncTransformValues _old, _new;
    private readonly RectF _before;

    private readonly struct FuncTransformValues
    {
        public readonly float ShiftX, ShiftY, ScaleX, ScaleY;
        public readonly byte FlipMask;
        public readonly bool ShowGhost;

        public FuncTransformValues(float shiftX, float shiftY, float scaleX, float scaleY,
            byte flipMask, bool showGhost)
        {
            ShiftX = float.IsFinite(shiftX) ? shiftX : 0f;
            ShiftY = float.IsFinite(shiftY) ? shiftY : 0f;
            ScaleX = ElemFuncTransform.SanitizeScale(scaleX);
            ScaleY = ElemFuncTransform.SanitizeScale(scaleY);
            FlipMask = (byte)(flipMask & 0x1F);
            ShowGhost = showGhost;
        }

        public static FuncTransformValues From(Stroke s)
            => s == null
                ? new FuncTransformValues(0f, 0f, 1f, 1f, 0, true)
                : new FuncTransformValues(s.FuncShiftX, s.FuncShiftY, s.FuncScaleX, s.FuncScaleY,
                    s.FuncFlipMask, s.FuncShowOrigGhost);

        public bool SameAs(in FuncTransformValues o)
            => ShiftX == o.ShiftX && ShiftY == o.ShiftY && ScaleX == o.ScaleX && ScaleY == o.ScaleY
               && FlipMask == o.FlipMask && ShowGhost == o.ShowGhost;
    }

    public override bool SelfManagesDirty => true;

    public bool HasChange => !_old.SameAs(_new);

    public SetFuncTransformAction(Stroke target, float shiftX, float shiftY,
        float scaleX, float scaleY, byte flipMask, bool showGhost)
    {
        _target = target;
        _old = FuncTransformValues.From(target);
        _new = new FuncTransformValues(shiftX, shiftY, scaleX, scaleY, flipMask, showGhost);
        _before = target != null ? target.PaddedBounds : RectF.Empty;
    }

    /// <summary>一键复位为恒等变换（平移 0/0、伸缩 1/1、mask 0、原图虚线恢复默认 true）。</summary>
    public static SetFuncTransformAction Reset(Stroke target)
        => new(target, 0f, 0f, 1f, 1f, 0, true);

    public override RectF AffectedBefore => _before;
    public override RectF AffectedAfter => _target != null ? _target.PaddedBounds : RectF.Empty;

    public override void Undo(InkDocument doc) => Apply(doc, _old);
    public override void Redo(InkDocument doc) => Apply(doc, _new);

    private void Apply(InkDocument doc, in FuncTransformValues v)
    {
        if (_target == null) return;
        doc.Dirty.Add(_target.PaddedBounds);
        _target.SetFuncTransform(v.ShiftX, v.ShiftY, v.ScaleX, v.ScaleY, v.FlipMask, v.ShowGhost);
        doc.Dirty.Add(_target.PaddedBounds);
        doc.StructureChangedSinceRender = true;
        doc.Version++;
    }
}

// ---------------------------------------------------------------------------

/// <summary>
/// 三件圆锥曲线试点的**属性开关**（渐近线 / 焦点三角形 / 坐标系 / 抛物线焦点 / 准线 / 双曲线 P 参数）
/// 一步撤销。旧/新各自标脏；几何缓存靠 `Stroke.Set*` 抬 `Revision` 失效。
/// </summary>
internal sealed class SetConicPropAction : EditAction
{
    public enum Prop
    {
        ShowAsymptotes, FocusTriangle, ShowAxes,
        /// <summary>局部坐标系网格（存 <see cref="Stroke.Grid"/>，2026-12-23 从「更多」里开）。</summary>
        AxesGrid,
        HyperbolaFocusTriangle, HyperbolaFocusPointU,
        ParabolaShowFocus, ParabolaShowDirectrix,
        /// <summary>抛物线的静态定义图示（PF / PD / 垂足 / PF = PD；2026-12-23 加）。</summary>
        ParabolaShowDefinition,
        /// <summary>初等函数：反比例面积矩形 / 指数对数反函数镜像 / 解析式标签 / 通用定义域区间最值 / 四线对比 / 通用动切线。</summary>
        FuncShowAreaRect, FuncShowInverse, FuncShowFormula, FuncShowInterval, FuncShowFourCompare, FuncShowTangent,
        /// <summary>正弦 / 余弦：续画周期数（1..3）。</summary>
        TrigPeriods,
        /// <summary>坐标系 / 数轴：短刻度线开关（复用 ShowAsymptotes 位）。</summary>
        AxisTicks,
        /// <summary>坐标系 / 数轴：刻度数字开关（复用 ParabolaShowDefinition 位；数轴取反相位）。</summary>
        AxisTickLabels,
        /// <summary>数轴：刻度数字显示开关（反相映射到 ParabolaShowDefinition）。</summary>
        NumberTickLabels,
        /// <summary>坐标系 2.0：y=x 参照线 / 象限标识 / 复平面 Re/Im。</summary>
        CoordRefYX, CoordQuadrants, CoordComplex,
        /// <summary>智能数轴：区间开关 / 左右端开闭 / 区间形态。</summary>
        NumberInterval, NumberLeftClosed, NumberRightClosed, NumberIntervalMode,
        /// <summary>立体几何：棱柱 / 棱锥 / 棱台底面边数（3..6，存 PrismSides）。</summary>
        PrismSides,
        /// <summary>立体几何：棱柱一族 3 档视角（1 标准 / 2 偏左 / 3 偏右，存 TrigPeriods）。</summary>
        SolidView,
        /// <summary>空间坐标系：轴标 x/y/z/O / xOy 坐标面 / 负半轴虚线 / 单位刻度（复用既有持久位）。</summary>
        SpaceLabels, SpaceXoyPlane, SpaceNegAxes, SpaceUnitTicks,
        /// <summary>顶点字母开关（三角形 / 长方体 / 棱锥 / 棱柱 / 棱台 / 圆 / 球；沿用 FuncShowFourCompare 持久位）。</summary>
        ShowVertexLabels,
        /// <summary>M4 自定义函数：导函数 / 零点与极值 / 水平穿线三开关（读写 CustomFuncFlags 低位）。</summary>
        CustomFuncShowDerivative, CustomFuncShowCriticalPoints, CustomFuncShowScanLine,
    }

    private readonly Stroke _target;
    private readonly Prop _prop;
    private readonly bool _oldBool, _newBool;
    private readonly float _oldFloat, _newFloat;
    private readonly int _oldInt, _newInt;
    private readonly RectF _before;

    public override bool SelfManagesDirty => true;

    public SetConicPropAction(Stroke target, Prop prop, bool value)
    {
        _target = target; _prop = prop; _newBool = value; _oldBool = OldBool(target, prop);
        _before = target.PaddedBounds;
    }

    public SetConicPropAction(Stroke target, float newValue)
    {
        _target = target; _prop = Prop.HyperbolaFocusPointU; _newFloat = newValue; _oldFloat = target.HyperbolaFocusPointU;
        _before = target.PaddedBounds;
    }

    public SetConicPropAction(Stroke target, int newPeriods)
    {
        _target = target; _prop = Prop.TrigPeriods;
        _newInt = Math.Clamp(newPeriods, 1, 3); _oldInt = Math.Clamp(target.TrigPeriods, 1, 3);
        _before = target.PaddedBounds;
    }

    /// <summary>自由四顶点三棱锥切到 4/5/6 棱 / 标准 3 点切换时，记录两侧点表以保证一步撤销无损。</summary>
    private Vector2[] _oldPrismPoints;
    private Vector2[] _newPrismPoints;

    /// <summary>数轴区间形态 0/1/2（有界 / 左射线 / 右射线）、棱柱边数 3..6、立体视角 1..3 一步撤销。</summary>
    public SetConicPropAction(Stroke target, Prop prop, int value)
    {
        _target = target; _prop = prop;
        _newInt = prop switch
        {
            Prop.PrismSides => Math.Clamp(value, Stroke.MinPrismSides, Stroke.MaxPrismSides),
            Prop.SolidView => Math.Clamp(value, 1, 3),
            _ => Math.Clamp(value, 0, 2),
        };
        _oldInt = prop switch
        {
            Prop.NumberIntervalMode => target.NumberIntervalMode,
            Prop.PrismSides => target.PrismSidesClamped,
            // 旧 .inkb 立体 raw TrigPeriods 可能是历史噪音；无 schema 标记时有效视角默认「标准」。
            Prop.SolidView => target.Solid2Schema ? Math.Clamp(target.TrigPeriods, 1, 3) : 1,
            _ => Math.Clamp(target.TrigPeriods, 1, 3),
        };
        // 自由四顶点三棱锥（4 点）→ 4/5/6 棱会折回 3 点标准模式：把旧 4 点 / 新 3 点都留住，
        // 撤销时恢复 4 点原样，重做时恢复折叠后的 3 点，做到一步撤销无损。
        if (prop == Prop.PrismSides && target.Kind == StrokeKind.Pyramid
            && target.Points.Count >= 4 && _newInt != Stroke.MinPrismSides)
        {
            _oldPrismPoints = CopyLocalPoints(target);
            _newPrismPoints = target.CollapseFreeTriPyramidPointsLocal();
        }
        _before = target.PaddedBounds;
    }

    private static Vector2[] CopyLocalPoints(Stroke s)
    {
        var a = new Vector2[s.Points.Count];
        for (int i = 0; i < a.Length; i++) a[i] = new Vector2(s.Points[i].X, s.Points[i].Y);
        return a;
    }

    private static bool OldBool(Stroke s, Prop prop)
    {
        // 旧 .inkb 立体（无 schema 标记）：这些复用位在新语义里一律视为关闭，
        // 避免历史 ShowAsymptotes=true 等噪音让首次点击被误判成「没变化」。
        if (Stroke.IsSolid2Kind(s.Kind) && !s.Solid2Schema
            && prop is Prop.ShowAsymptotes or Prop.ParabolaShowDefinition
                     or Prop.FuncShowFormula or Prop.FuncShowInverse or Prop.ShowVertexLabels)
            return false;
        // 旧 .inkb 三角形 / 圆（无平面几何 2.0 schema 标记）：复用位一律按关闭处理。
        if (Stroke.IsPlaneGeom2Kind(s.Kind) && !s.PlaneGeom2Schema
            && prop is Prop.ShowAsymptotes or Prop.ParabolaShowDefinition
                     or Prop.FuncShowFormula or Prop.FuncShowInverse
                     or Prop.FuncShowInterval or Prop.FocusTriangle or Prop.ShowVertexLabels)
            return false;
        return prop switch
        {
        Prop.ShowAsymptotes => s.ShowAsymptotes,
        Prop.FocusTriangle => s.FocusTriangle,
        Prop.ShowAxes => s.ShowAxes,
        Prop.AxesGrid => s.Grid,
        Prop.HyperbolaFocusTriangle => s.HyperbolaFocusTriangle,
        Prop.ParabolaShowFocus => s.ParabolaShowFocus,
        Prop.ParabolaShowDirectrix => s.ParabolaShowDirectrix,
        Prop.ParabolaShowDefinition => s.ParabolaShowDefinition,
        Prop.FuncShowAreaRect => s.FuncShowAreaRect,
        Prop.FuncShowInverse => s.FuncShowInverse,
        Prop.FuncShowFormula => s.FuncShowFormula,
        Prop.FuncShowInterval => s.FuncShowInterval,
        Prop.FuncShowFourCompare => s.FuncShowFourCompare,
        Prop.FuncShowTangent => s.FuncShowTangent,
        Prop.AxisTicks => s.ShowAsymptotes,
        Prop.AxisTickLabels => s.ParabolaShowDefinition,
        Prop.NumberTickLabels => s.NumberShowTickLabels,
        Prop.CoordRefYX => s.FuncShowFormula,
        Prop.CoordQuadrants => s.FuncShowInverse,
        Prop.CoordComplex => s.FuncShowAreaRect,
        Prop.NumberInterval => s.FuncShowInterval,
        Prop.NumberLeftClosed => s.NumberIntervalLeftClosed,
        Prop.NumberRightClosed => s.NumberIntervalRightClosed,
        Prop.SpaceLabels => s.SpaceCoordShowLabels,
        Prop.SpaceXoyPlane => s.SpaceCoordShowXoyPlane,
        Prop.SpaceNegAxes => s.SpaceCoordShowNegAxes,
        Prop.SpaceUnitTicks => s.SpaceCoordShowUnitTicks,
        Prop.ShowVertexLabels => s.ShowVertexLabels,
        Prop.CustomFuncShowDerivative => s.CustomFuncShowDerivative,
        Prop.CustomFuncShowCriticalPoints => s.CustomFuncShowCriticalPoints,
        Prop.CustomFuncShowScanLine => s.CustomFuncShowScanLine,
        _ => false,
        };
    }

    /// <summary>值真的变了吗（没变就不进撤销栈）。</summary>
    public bool HasChange => _prop switch
    {
        Prop.HyperbolaFocusPointU => !(_oldFloat.Equals(_newFloat) || (float.IsNaN(_oldFloat) && float.IsNaN(_newFloat))),
        Prop.TrigPeriods or Prop.NumberIntervalMode or Prop.PrismSides or Prop.SolidView => _oldInt != _newInt,
        _ => _oldBool != _newBool,
    };

    public override RectF AffectedBefore => _before;
    public override RectF AffectedAfter => _target.PaddedBounds;

    public override void Undo(InkDocument doc) => Apply(doc, old: true);
    public override void Redo(InkDocument doc) => Apply(doc, old: false);

    private void Apply(InkDocument doc, bool old)
    {
        doc.Dirty.Add(_target.PaddedBounds);
        // 立体对象：首次改动前把旧 .inkb 的历史噪音位归零并打上新 schema 标记（复用 FuncShowAreaRect 位），
        // 之后存盘重开能按立体辅助字段原样恢复；新对象本身已有标记，这里是幂等 no-op。
        if (Stroke.IsSolid2Kind(_target.Kind)) _target.PrepareSolid2Edit();
        if (Stroke.IsPlaneGeom2Kind(_target.Kind)) _target.PreparePlaneGeom2Edit();
        if (_target.Kind == StrokeKind.SpaceCoordinate) _target.PrepareSpaceCoordEdit();
        switch (_prop)
        {
            case Prop.ShowAsymptotes: _target.SetShowAsymptotes(old ? _oldBool : _newBool); break;
            case Prop.FocusTriangle: _target.SetFocusTriangle(old ? _oldBool : _newBool); break;
            case Prop.ShowAxes: _target.SetShowAxes(old ? _oldBool : _newBool); break;
            case Prop.AxesGrid:
                _target.Grid = old ? _oldBool : _newBool;
                _target.InvalidateMetrics();
                break;
            case Prop.HyperbolaFocusTriangle: _target.SetHyperbolaFocusTriangle(old ? _oldBool : _newBool); break;
            case Prop.HyperbolaFocusPointU: _target.SetHyperbolaFocusPointU(old ? _oldFloat : _newFloat); break;
            case Prop.ParabolaShowFocus: _target.SetParabolaShowFocus(old ? _oldBool : _newBool); break;
            case Prop.ParabolaShowDirectrix: _target.SetParabolaShowDirectrix(old ? _oldBool : _newBool); break;
            case Prop.ParabolaShowDefinition: _target.SetParabolaShowDefinition(old ? _oldBool : _newBool); break;
            case Prop.FuncShowAreaRect: _target.SetFuncShowAreaRect(old ? _oldBool : _newBool); break;
            case Prop.FuncShowInverse: _target.SetFuncShowInverse(old ? _oldBool : _newBool); break;
            case Prop.FuncShowFormula: _target.SetFuncShowFormula(old ? _oldBool : _newBool); break;
            case Prop.FuncShowInterval: _target.SetFuncShowInterval(old ? _oldBool : _newBool); break;
            case Prop.FuncShowFourCompare: _target.SetFuncShowFourCompare(old ? _oldBool : _newBool); break;
            case Prop.FuncShowTangent: _target.SetFuncShowTangent(old ? _oldBool : _newBool); break;
            case Prop.TrigPeriods: _target.SetTrigPeriods(old ? _oldInt : _newInt); break;
            case Prop.AxisTicks: _target.SetShowAsymptotes(old ? _oldBool : _newBool); break;
            case Prop.AxisTickLabels: _target.SetParabolaShowDefinition(old ? _oldBool : _newBool); break;
            case Prop.NumberTickLabels: _target.NumberShowTickLabels = old ? _oldBool : _newBool; break;
            case Prop.CoordRefYX: _target.SetFuncShowFormula(old ? _oldBool : _newBool); break;
            case Prop.CoordQuadrants: _target.SetFuncShowInverse(old ? _oldBool : _newBool); break;
            case Prop.CoordComplex: _target.SetFuncShowAreaRect(old ? _oldBool : _newBool); break;
            case Prop.NumberInterval: _target.SetFuncShowInterval(old ? _oldBool : _newBool); break;
            case Prop.NumberLeftClosed: _target.NumberIntervalLeftClosed = old ? _oldBool : _newBool; break;
            case Prop.NumberRightClosed: _target.NumberIntervalRightClosed = old ? _oldBool : _newBool; break;
            case Prop.NumberIntervalMode: _target.NumberIntervalMode = old ? _oldInt : _newInt; break;
            case Prop.PrismSides:
                _target.SetPrismSides(old ? _oldInt : _newInt);
                if (_oldPrismPoints != null && _newPrismPoints != null)
                    doc.ApplyGeometryCore(_target, old ? _oldPrismPoints : _newPrismPoints);
                break;
            case Prop.SolidView: _target.SetSolidViewIndex((old ? _oldInt : _newInt) - 1); break;
            case Prop.SpaceLabels: _target.SetSpaceCoordShowLabels(old ? _oldBool : _newBool); break;
            case Prop.SpaceXoyPlane: _target.SetSpaceCoordShowXoyPlane(old ? _oldBool : _newBool); break;
            case Prop.SpaceNegAxes: _target.SetSpaceCoordShowNegAxes(old ? _oldBool : _newBool); break;
            case Prop.SpaceUnitTicks: _target.SetSpaceCoordShowUnitTicks(old ? _oldBool : _newBool); break;
            case Prop.ShowVertexLabels: _target.SetShowVertexLabels(old ? _oldBool : _newBool); break;
            case Prop.CustomFuncShowDerivative:
                _target.SetCustomFuncFlags((byte)((_target.CustomFuncFlags & ~Stroke.CustomFlagDerivative)
                    | ((old ? _oldBool : _newBool) ? Stroke.CustomFlagDerivative : 0)));
                break;
            case Prop.CustomFuncShowCriticalPoints:
                _target.SetCustomFuncFlags((byte)((_target.CustomFuncFlags & ~Stroke.CustomFlagCriticalPoints)
                    | ((old ? _oldBool : _newBool) ? Stroke.CustomFlagCriticalPoints : 0)));
                break;
            case Prop.CustomFuncShowScanLine:
                _target.SetCustomFuncFlags((byte)((_target.CustomFuncFlags & ~Stroke.CustomFlagScanLine)
                    | ((old ? _oldBool : _newBool) ? Stroke.CustomFlagScanLine : 0)));
                break;
        }
        // 开关 / 周期 / 辅助元素会改 PaddedBounds，分块查询依赖的空间索引必须同步。
        doc.RefreshStrokeGrid(_target);
        doc.Dirty.Add(_target.PaddedBounds);
        doc.StructureChangedSinceRender = true;
        doc.Version++;
    }
}

/// <summary>
/// 长方体「正方体规整」动作：宽 = 高、深度 = 宽 × 0.35（标准斜二测），一步撤销 / 重做。
/// </summary>
internal sealed class SetCuboidRegularizeAction : EditAction
{
    private readonly Stroke _target;
    private readonly Vector2[] _oldPoints, _newPoints;
    private readonly RectF _before;

    public override bool SelfManagesDirty => true;

    public bool HasChange
    {
        get
        {
            if (_oldPoints.Length != _newPoints.Length) return true;
            for (int i = 0; i < _oldPoints.Length; i++)
                if (Vector2.Distance(_oldPoints[i], _newPoints[i]) > 1e-3f) return true;
            return false;
        }
    }

    public SetCuboidRegularizeAction(Stroke target)
    {
        _target = target;
        _oldPoints = CopyPoints(target);
        _target.PrepareSolid2Edit();
        _newPoints = target.Kind == StrokeKind.Cuboid && target.Points.Count >= 2
            ? target.CuboidRegularizePointsLocal()
            : CopyPoints(target);
        _before = target.PaddedBounds;
    }

    public override RectF AffectedBefore => _before;
    public override RectF AffectedAfter => _target.PaddedBounds;

    public override void Undo(InkDocument doc) => Apply(doc, _oldPoints);
    public override void Redo(InkDocument doc) => Apply(doc, _newPoints);

    private void Apply(InkDocument doc, Vector2[] pts)
    {
        doc.Dirty.Add(_target.PaddedBounds);
        _target.PrepareSolid2Edit();
        doc.ApplyGeometryCore(_target, pts);
        doc.Dirty.Add(_target.PaddedBounds);
    }

    private static Vector2[] CopyPoints(Stroke s)
    {
        var a = new Vector2[s.Points.Count];
        for (int i = 0; i < a.Length; i++) a[i] = new Vector2(s.Points[i].X, s.Points[i].Y);
        return a;
    }
}

// ---------------------------------------------------------------------------

/// <summary>
/// 空间坐标系「标准斜二测 135°」动作：y 水平向右、z 竖直向上、x 朝左下方 135° 且约 0.65×，
/// 原点不动，一步撤销 / 重做。
/// </summary>
internal sealed class SetSpaceCoordStandard135Action : EditAction
{
    private readonly Stroke _target;
    private readonly Vector2[] _oldPoints, _newPoints;
    private readonly RectF _before;

    public override bool SelfManagesDirty => true;

    public bool HasChange
    {
        get
        {
            if (_oldPoints.Length != _newPoints.Length) return true;
            for (int i = 0; i < _oldPoints.Length; i++)
                if (Vector2.Distance(_oldPoints[i], _newPoints[i]) > 1e-3f) return true;
            return false;
        }
    }

    public SetSpaceCoordStandard135Action(Stroke target)
    {
        _target = target;
        _oldPoints = CopyPoints(target);
        _target.PrepareSpaceCoordEdit();
        _newPoints = target.Kind == StrokeKind.SpaceCoordinate && target.Points.Count >= 4
            ? target.SpaceCoordStandard135PointsLocal()
            : CopyPoints(target);
        _before = target.PaddedBounds;
    }

    public override RectF AffectedBefore => _before;
    public override RectF AffectedAfter => _target.PaddedBounds;

    public override void Undo(InkDocument doc) => Apply(doc, _oldPoints);
    public override void Redo(InkDocument doc) => Apply(doc, _newPoints);

    private void Apply(InkDocument doc, Vector2[] pts)
    {
        doc.Dirty.Add(_target.PaddedBounds);
        _target.PrepareSpaceCoordEdit();
        doc.ApplyGeometryCore(_target, pts);
        doc.Dirty.Add(_target.PaddedBounds);
    }

    private static Vector2[] CopyPoints(Stroke s)
    {
        var a = new Vector2[s.Points.Count];
        for (int i = 0; i < a.Length; i++) a[i] = new Vector2(s.Points[i].X, s.Points[i].Y);
        return a;
    }
}

// ---------------------------------------------------------------------------

/// <summary>
/// 三件圆锥曲线的**改几何**动作（实轴换向 / 开口换向 / 后续手柄拖动）：
/// 同时保存点表与 `CurveAxis`（抛物线/双曲线朝向在模型里是字段 + 点表共同表达），
/// 旧/新各自一块脏区。
/// </summary>
internal sealed class SetConicGeometryAction : EditAction
{
    private readonly Stroke _target;
    private readonly Vector2[] _oldPoints, _newPoints;
    private readonly CurveAxis _oldAxis, _newAxis;
    private readonly RectF _before;

    public override bool SelfManagesDirty => true;

    public SetConicGeometryAction(Stroke target, IReadOnlyList<Vector2> newPoints, CurveAxis newAxis)
    {
        _target = target;
        _oldPoints = ConicAuxGeometry.CopyPoints(target);
        _newPoints = new Vector2[newPoints.Count];
        for (int i = 0; i < newPoints.Count; i++) _newPoints[i] = newPoints[i];
        _oldAxis = target.CurveAxis;
        _newAxis = newAxis;
        _before = target.PaddedBounds;
    }

    public override RectF AffectedBefore => _before;
    public override RectF AffectedAfter => _target.PaddedBounds;

    public override void Undo(InkDocument doc) => Apply(doc, _oldPoints, _oldAxis);
    public override void Redo(InkDocument doc) => Apply(doc, _newPoints, _newAxis);

    private void Apply(InkDocument doc, Vector2[] points, CurveAxis axis)
    {
        doc.Dirty.Add(_target.PaddedBounds);
        _target.CurveAxis = axis;
        doc.ApplyGeometryCore(_target, points);
        doc.Dirty.Add(_target.PaddedBounds);
    }
}

// ---------------------------------------------------------------------------

