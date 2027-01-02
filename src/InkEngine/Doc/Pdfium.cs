// [职责] PDFium 最小接入：无锁内存快照打开/渲染/附件/元信息读取与文档生命周期。
// [测试] --doctest / --pdftest / --unittest DocPageSync

using System.Runtime.InteropServices;
using System.Text;

namespace InkEngine;

/// <summary>
/// PDFium 的最小接入：**P/Invoke 直连，不走 PDFiumSharp 之类的托管包装**。
///
/// 为什么自己写这 11 个函数（而不是引一个包）：
///   ① NativeAOT 下纯 DllImport 最稳（无 COM/WinRT 投影、无反射、无 trim 风险）；
///   ② 我们只要 5 件事——开文档 / 页数 / 页尺寸 / 渲一页 / 关文档；
///   ③ 渲染**直接进我们自己分配的 BGRA 缓冲**（FPDFBitmap_CreateEx 包我们的数组），
///      零额外拷贝，出门就是 <see cref="ImageData.Adopt"/> 要的格式。
///
/// 许可：PDFium 本体 BSD-3-Clause，第三方（freetype/harfbuzz/icu/libjpeg 等）全宽松。
/// 详见 src/InkEngine/THIRD-PARTY-NOTICES.md。
///
/// ⚠ **线程安全**：PDFium 自己不是线程安全的，而本仓库现在**真的**有两条线程碰它
/// （补丁 worker 在后台渲一块区域，UI 线程开/关文档、读页尺寸）。所以：
///   · 所有碰句柄的调用都在 <see cref="Gate"/> 里（开、关、页尺寸、整页渲、区域渲）；
///   · **句柄是否为空也在锁里查**——"读字段 → 调原生"之间句柄可能刚被另一条线程关掉，
///     在外面查等于没查（2026-11-16 评审 P0-1）。
/// </summary>
internal static class Pdfium
{
    private const string Lib = "pdfium";

    // ---- FPDFBitmap 格式与渲染标志（fpdfview.h）--------------------------------
    private const int FPDFBitmap_BGRA = 4;
    private const uint FPDF_ANNOT = 0x01;          // 把 PDF 自带的批注也画出来
    private const uint White = 0xFFFFFFFF;

    /// <summary>单页位图像素上限（约 24MP ≈ 96MB CPU）：极端长页/超大幅面按它缩，别把内存吃掉。</summary>
    public const long MaxPagePixels = 24_000_000;

    // ---- 最小接口面 ------------------------------------------------------------------
    /// <summary>
    /// 初始化配置（fpdfview.h：`version` 必须 = 2；其余 0 = 用默认字体路径、自己建 isolate）。
    /// 官方 getting-started 与 PDFiumSharp 的布局一致：
    /// version / m_pUserFontPaths / m_pIsolate / m_v8EmbedderSlot。
    /// （不直接用 `FPDF_InitLibrary()`：头文件明说那是兼容壳、将来废弃。）
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct FPDF_LIBRARY_CONFIG
    {
        public int Version;
        public IntPtr UserFontPaths;
        public IntPtr Isolate;
        public uint V8EmbedderSlot;
    }

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDF_InitLibraryWithConfig(ref FPDF_LIBRARY_CONFIG config);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDF_InitLibrary();

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDF_LoadDocument(byte[] filePathUtf8, byte[] passwordUtf8);

    /// <summary>从内存缓冲加载 PDF（缓冲必须保持固定到 FPDF_CloseDocument；见 PdfiumDoc 持有）。</summary>
    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDF_LoadMemDocument(IntPtr dataBuf, int size, byte[] passwordUtf8);

    /// <summary>读 PDF 文档元信息（tag 为 ASCII；返回 UTF-16LE 所需字节数，含结尾 0）。</summary>
    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern uint FPDF_GetMetaText(IntPtr document, byte[] tagAsciiZ,
                                               byte[] bufferUtf16, uint buflen);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDF_CloseDocument(IntPtr document);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDF_GetPageCount(IntPtr document);

    /// <summary>
    /// ⚠ `FPDF_GetPageSizeByIndexF(doc, index, FS_SIZEF* size)` 的第三个参数是**结构体指针**。
    /// 第一版照着"两个 out float"写（看着像）→ 原生代码往第一个 out 的地址写 8 字节，
    /// 栈被踩 → 打开 PDF 后**访问违例闪退**（2026-10-07 实测，自检当场抓住）。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct FS_SIZEF
    {
        public float Width, Height;
    }

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern bool FPDF_GetPageSizeByIndexF(IntPtr document, int pageIndex, ref FS_SIZEF size);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDF_LoadPage(IntPtr document, int pageIndex);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDF_ClosePage(IntPtr page);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDFBitmap_CreateEx(int width, int height, int format,
                                                     IntPtr firstScan, int stride);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern bool FPDFBitmap_FillRect(IntPtr bitmap, int left, int top,
                                                   int width, int height, uint color);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDFBitmap_Destroy(IntPtr bitmap);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDF_RenderPageBitmap(IntPtr bitmap, IntPtr page,
                                                     int startX, int startY, int sizeX, int sizeY,
                                                     int rotate, int flags);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern uint FPDF_GetLastError();

    // ---- 内嵌附件（B 方案：可回编笔记数据；fpdf_attachment.h）------------------------
    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDFDoc_GetAttachmentCount(IntPtr document);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDFDoc_GetAttachment(IntPtr document, int index);

    /// <summary>返回文件名的**字节数**（UTF-16LE）；buffer 够长才写入。</summary>
    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern uint FPDFAttachment_GetName(IntPtr attachment, byte[] buffer, uint buflen);

    /// <summary>返回 true 时 outLen 才是有效长度；buffer 够长才写入文件内容。</summary>
    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern bool FPDFAttachment_GetFile(IntPtr attachment, byte[] buffer,
                                                      uint buflen, out uint outLen);

    // ---- 加载与就绪 ------------------------------------------------------------------
    /// <summary>
    /// 全局锁：PDFium 不是线程安全的，**所有**碰文档句柄的调用都要在它里面。
    /// internal 是为了让 <see cref="PdfiumDoc"/> 的 Dispose/Size 也用同一把锁。
    /// </summary>
    internal static readonly object Gate = new();
    private static bool _tried;
    private static string _loadError;
    private static int _available = -1;      // -1 未探测 / 0 无 / 1 有；安装卸载后重置

    /// <summary>本进程是否已经成功加载过 PDFium（决定更新后能否立即重载）。</summary>
    public static bool IsLoaded
    {
        get { lock (Gate) return _tried && _loadError == null; }
    }

    /// <summary>插件安装/卸载后重置加载状态，实现免重启热加载。</summary>
    public static void ResetLoadState()
    {
        lock (Gate)
        {
            _tried = false;
            _loadError = null;
            _available = -1;
            Volatile.Write(ref _availableFast, 0);   // [10.2.1] 快速快照也要失效
        }
    }

    /// <summary>只让“是否可用”缓存失效，不动已加载的 PDFium（手动刷新插件目录时用）。</summary>
    public static void InvalidateAvailability()
    {
        lock (Gate)
        {
            _available = -1;
            Volatile.Write(ref _availableFast, 0);   // [10.2.1] 快速快照也要失效
        }
    }

    // [10.2.1 修复] 无锁读快照：0 未知 / 1 有 / 2 无。
    //
    // 为什么要它：10.2.0 把 `Pdfium.IsLibraryPresent()` 放进了 `SnapshotState()`，
    // 而那个快照每帧会被读很多次（实测 8 秒 934 次）。原来的实现每次都进 `Gate`
    // 这把 PDFium **全局文档锁**，和渲染线程抢锁：实测单次 2.5ms、8 秒累计 2.3s，
    // 直接把帧时间从 5ms 拖到 250–330ms（用户报"10.2.0 非常卡顿"的根因）。
    //
    // 现在常态路径只读一个 int（无锁），只有**第一次**（或安装/卸载后）才真去探盘。
    private static int _availableFast;      // 0 未知 / 1 有 / 2 无

    /// <summary>不加载原生库，快速判断本地是否已有可用的 pdfium.dll；安装/卸载后重置缓存。</summary>
    public static bool IsLibraryPresent()
    {
        int fast = Volatile.Read(ref _availableFast);
        if (fast != 0) return fast == 1;

        lock (Gate)
        {
            // 双检：进锁前别人可能已经探完了。
            fast = Volatile.Read(ref _availableFast);
            if (fast != 0) return fast == 1;

            if (_available < 0)
                _available = ResolveDllPath() != null ? 1 : 0;
            Volatile.Write(ref _availableFast, _available == 1 ? 1 : 2);
            return _available == 1;
        }
    }

    /// <summary>
    /// 确保 pdfium.dll 能加载（并初始化一次库）。返回 false 时 <paramref name="error"/>
    /// 是一句给用户看的提示。**懒加载**：第一次真要用 PDF 才走这里（不调用 = 零开销）。
    /// </summary>
    public static bool EnsureLoaded(out string error)
    {
        lock (Gate)
        {
            error = _loadError;
            if (_tried) return _loadError == null;
            _tried = true;

            try
            {
                if (!IsLibraryPresent())
                {
                    _loadError = "未安装 PDF 批注组件，请在「更多 → 插件」一键下载或导入离线包";
                    error = _loadError;
                    Console.WriteLine("    [文档] " + _loadError);
                    return false;
                }
                PreloadIfNotBesideExe();
                // 官方姿势（getting-started）：version = 2，其余全零。
                // 老一点的构建没有 WithConfig 这个入口时才退回兼容壳。
                try
                {
                    var cfg = new FPDF_LIBRARY_CONFIG { Version = 2 };
                    FPDF_InitLibraryWithConfig(ref cfg);
                }
                catch (EntryPointNotFoundException)
                {
                    FPDF_InitLibrary();
                }
                return true;
            }
            catch (Exception ex)
            {
                _loadError = "未安装 PDF 批注组件，请在「更多 → 插件」一键下载或导入离线包：" + ex.Message;
                error = _loadError;
                Console.WriteLine("    [文档] " + _loadError);
                return false;
            }
        }
    }

    /// <summary>
    /// 按优先级定位 pdfium.dll：
    /// 1. 插件目录（便携 plugins\pdfium → 用户 %LOCALAPPDATA%\InkTeach\plugins\pdfium）；
    /// 2. 程序同目录 pdfium.dll（兼容旧版与开发输出目录）；
    /// 3. 开发兜底 vendor\pdfium-win-x64\bin\pdfium.dll。
    /// </summary>
    private static string ResolveDllPath()
    {
        string pluginDll = PluginPaths.FindInstalledEntry("pdfium", "pdfium.dll");
        if (!string.IsNullOrEmpty(pluginDll)) return pluginDll;

        // 兼容 10.1 以前“只拷贝 pdfium.dll、没写 plugin.json”的旧安装：
        // 不把它算成已安装插件，但 PDF 仍能继续用，避免升级后突然打不开。
        string legacyPortable = Path.Combine(PluginPaths.PortablePluginsDir, "pdfium", "pdfium.dll");
        if (File.Exists(legacyPortable)) return legacyPortable;
        string legacyUser = Path.Combine(PluginPaths.UserPluginsDir, "pdfium", "pdfium.dll");
        if (File.Exists(legacyUser)) return legacyUser;

        string baseDir = AppContext.BaseDirectory;
        string beside = Path.Combine(baseDir, "pdfium.dll");
        if (File.Exists(beside)) return beside;

        var d = new DirectoryInfo(baseDir);
        for (int i = 0; i < 6 && d != null; i++, d = d.Parent)
        {
            string p = Path.Combine(d.FullName, "vendor", "pdfium-win-x64", "bin", "pdfium.dll");
            if (File.Exists(p)) return p;
        }
        return null;
    }

    private static void PreloadIfNotBesideExe()
    {
        string resolved = ResolveDllPath();
        if (string.IsNullOrEmpty(resolved)) return;

        string beside = Path.Combine(AppContext.BaseDirectory, "pdfium.dll");
        if (string.Equals(Path.GetFullPath(resolved), Path.GetFullPath(beside), StringComparison.OrdinalIgnoreCase))
            return;

        NativeLibrary.Load(resolved);
        Console.WriteLine("    [文档] pdfium.dll 来自：" + resolved);
    }

    /// <summary>UTF-8 + NUL 结尾（FPDF_LoadDocument 的文件名按 UTF-8 解释，中文路径必须这么传）。</summary>
    private static byte[] Utf8Z(string s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        var b = Encoding.UTF8.GetBytes(s);
        var z = new byte[b.Length + 1];
        Array.Copy(b, z, b.Length);
        return z;
    }

    // ======================================================================
    //  文档
    // ======================================================================

    /// <summary>内存快照上限：64MB 以内的 PDF 一次性无锁读入内存，打开期间不锁原文件。</summary>
    private const long MaxMemSnapshotBytes = 64L * 1024 * 1024;

    private static bool TryLoadSnapshot(string path, out byte[] bytes)
    {
        bytes = null;
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists || fi.Length <= 0 || fi.Length > MaxMemSnapshotBytes) return false;
            var buf = new byte[(int)fi.Length];
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                                           FileShare.ReadWrite | FileShare.Delete))
            {
                int read = 0;
                while (read < buf.Length)
                {
                    int got = fs.Read(buf, read, buf.Length - read);
                    if (got <= 0) break;
                    read += got;
                }
                if (read != buf.Length) return false;
            }
            bytes = buf;
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[文档] PDF 内存快照读取失败，回退直接加载：" + ex.Message);
            return false;
        }
    }

    private static string DescribeOpenError(uint code)
        => code switch
        {
            1 => "文件读不了（不存在或没权限）",
            2 => "不是有效的 PDF 文件",
            3 => "PDF 文件损坏",
            4 => "PDF 有密码，暂不支持",
            _ => $"打开 PDF 失败（错误码 {code}）",
        };

    /// <summary>打开一份 PDF。失败时 <paramref name="error"/> 是一句提示（加密 / 损坏都走这里）。</summary>
    public static bool Open(string path, out PdfiumDoc doc, out string error)
    {
        doc = null;
        error = null;
        if (!EnsureLoaded(out error)) return false;

        // 64MB 以内：读一份内存快照交给 PDFium（FPDF_LoadMemDocument）。
        // 目的：打开期间**不锁原文件句柄**，老师可在 Word/WPS/Acrobat 里原地覆写保存，
        // 也不会读到写了一半的残缺页；GCHandle 由 PdfiumDoc 持有到 CloseDocument 之后才释放。
        bool hasSnapshot = TryLoadSnapshot(path, out var bytes);
        GCHandle pin = default;

        lock (Gate)
        {
            IntPtr handle = IntPtr.Zero;
            try
            {
                if (hasSnapshot)
                {
                    pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
                    handle = FPDF_LoadMemDocument(pin.AddrOfPinnedObject(), bytes.Length, null);
                }
                else
                {
                    handle = FPDF_LoadDocument(Utf8Z(path), null);
                }
            }
            catch (Exception ex)
            {
                if (hasSnapshot && pin.IsAllocated) pin.Free();
                error = "打开 PDF 失败：" + ex.Message;
                return false;
            }

            if (handle == IntPtr.Zero)
            {
                if (hasSnapshot && pin.IsAllocated) pin.Free();
                error = DescribeOpenError(FPDF_GetLastError());
                return false;
            }

            int count = FPDF_GetPageCount(handle);
            if (count <= 0)
            {
                FPDF_CloseDocument(handle);
                if (hasSnapshot && pin.IsAllocated) pin.Free();
                error = "这份 PDF 一页都没有";
                return false;
            }

            doc = new PdfiumDoc(handle, count, hasSnapshot ? bytes : null,
                                hasSnapshot ? pin : default);
            return true;
        }
    }

    // ---- 给 PdfiumDoc 用的内部帮手（都在锁里，句柄也在锁里查）----------------------

    /// <summary>
    /// 页尺寸。**锁里读句柄**：关文档那条线程可能正在关它，锁外读到的句柄
    /// 下一秒就可能是野指针。
    /// </summary>
    internal static bool PageSize(PdfiumDoc owner, int index, out float w, out float h)
    {
        w = 595f;
        h = 842f;
        if (owner == null) return false;
        lock (Gate)
        {
            IntPtr doc = owner.Handle;
            if (doc == IntPtr.Zero) return false;
            var size = default(FS_SIZEF);
            bool ok = FPDF_GetPageSizeByIndexF(doc, index, ref size);
            if (ok) { w = size.Width; h = size.Height; }
            return ok;
        }
    }

    /// <summary>
    /// 读一个内嵌附件（B 方案回编数据）。名字按 UTF-16 比较、忽略大小写。
    /// 返回 false = 没有这个附件 / 读不出来（调用方按“普通 PDF”处理，不报错）。
    /// </summary>
    internal static bool ReadAttachment(PdfiumDoc owner, string name, out byte[] data)
    {
        data = null;
        if (owner == null || string.IsNullOrEmpty(name)) return false;
        lock (Gate)
        {
            IntPtr doc = owner.Handle;
            if (doc == IntPtr.Zero) return false;

            int count = FPDFDoc_GetAttachmentCount(doc);
            for (int i = 0; i < count; i++)
            {
                IntPtr att = FPDFDoc_GetAttachment(doc, i);
                if (att == IntPtr.Zero) continue;

                uint nameBytes = FPDFAttachment_GetName(att, null, 0);
                if (nameBytes < 2 || nameBytes > 4096) continue;
                var nameBuf = new byte[nameBytes];
                if (FPDFAttachment_GetName(att, nameBuf, nameBytes) < 2) continue;
                string actual = Encoding.Unicode.GetString(nameBuf).TrimEnd('\0');
                if (!string.Equals(actual, name, StringComparison.OrdinalIgnoreCase)) continue;

                if (!FPDFAttachment_GetFile(att, null, 0, out uint len) || len == 0 || len > int.MaxValue)
                    continue;
                var buf = new byte[len];
                if (!FPDFAttachment_GetFile(att, buf, len, out uint got) || got != len) continue;
                data = buf;
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// 读一个 PDF 元信息字段（Creator / Producer / ModDate 等）。没有/读不出来返回 false。
    /// </summary>
    internal static bool ReadMetaText(PdfiumDoc owner, string tag, out string value)
    {
        value = "";
        if (owner == null || string.IsNullOrEmpty(tag)) return false;
        lock (Gate)
        {
            IntPtr doc = owner.Handle;
            if (doc == IntPtr.Zero) return false;
            byte[] tagBytes = Encoding.ASCII.GetBytes(tag);
            var tagZ = new byte[tagBytes.Length + 1];
            Array.Copy(tagBytes, tagZ, tagBytes.Length);

            uint need = FPDF_GetMetaText(doc, tagZ, null, 0);
            if (need < 2 || need > 64 * 1024) return false;
            var buf = new byte[need];
            uint got = FPDF_GetMetaText(doc, tagZ, buf, need);
            if (got < 2 || got > need) return false;
            int len = (int)Math.Min(got, need) - 2;      // 去掉结尾 UTF-16 NUL
            if (len <= 0) return false;
            value = Encoding.Unicode.GetString(buf, 0, len).TrimEnd('\0');
            return value.Length > 0;
        }
    }

    /// <summary>关文档（和渲染同一把锁；句柄为空不调原生）。</summary>
    internal static void CloseDoc(IntPtr doc)
    {
        if (doc == IntPtr.Zero) return;
        lock (Gate) FPDF_CloseDocument(doc);
    }

    /// <summary>
    /// 渲一页进**我们自己的数组**：白底、按输出尺寸缩放（PDFium 自己缩），返回 BGRA。
    /// </summary>
    internal static unsafe byte[] Render(PdfiumDoc owner, int index, int outW, int outH)
    {
        if (owner == null || outW <= 0 || outH <= 0) return null;

        lock (Gate)
        {
            IntPtr doc = owner.Handle;      // 锁里再查：句柄可能已经被关文档那条线程放掉
            if (doc == IntPtr.Zero) return null;
            var buf = new byte[(long)outW * outH * 4];

            fixed (byte* p = buf)
            {
                IntPtr bitmap = FPDFBitmap_CreateEx(outW, outH, FPDFBitmap_BGRA, (IntPtr)p, outW * 4);
                if (bitmap == IntPtr.Zero) return null;
                try
                {
                    FPDFBitmap_FillRect(bitmap, 0, 0, outW, outH, White);
                    IntPtr page = FPDF_LoadPage(doc, index);
                    if (page == IntPtr.Zero) return null;
                    try
                    {
                        FPDF_RenderPageBitmap(bitmap, page, 0, 0, outW, outH, 0, (int)FPDF_ANNOT);
                    }
                    finally { FPDF_ClosePage(page); }
                }
                finally { FPDFBitmap_Destroy(bitmap); }
            }
            return buf;
        }
    }
    /// <summary>
    /// 渲一页的**一块区域**（设备像素）进我们自己的数组：白底、整页按
    /// <paramref name="fullW"/>×<paramref name="fullH"/> 缩放，只有
    /// [rx,rx+rw)×[ry,ry+rh) 那块落进缓冲。
    ///
    /// 做法：`FPDF_RenderPageBitmap` 的 startX/startY 是**目标位图里的起点**，
    /// 负值把整页坐标平移过来（PDFium 会按设备裁剪自动只画落在缓冲里的部分），
    /// 所以 `startX = -rx` 就是"整页渲完后裁出这一块"。
    /// **不用 `FPDF_RenderPageBitmapWithMatrix`**：矩阵版对裁剪/旋转/表单的行为
    /// 和整页版不是一套（缩放过 1 倍以上时字重会变），这里要和底图逐像素同一套渲染路径。
    /// 区域渲染和整页渲染在重叠区必须逐像素一致（`--zoomtest` 有对照断言）。
    ///
    /// <paramref name="reuse"/>：调用方自带的缓冲（高清补丁的单槽复用，2026-11-16）。
    /// 够长就**原地写**并原样返回同一个数组，不够长 / 为 null 才新分配——
    /// 像素输出与"每次新分配"逐字节相同（白底铺满 rw×rh，再渲这一块）。
    /// </summary>
    internal static unsafe byte[] RenderRegion(PdfiumDoc owner, int index, int fullW, int fullH,
                                               int rx, int ry, int rw, int rh, byte[] reuse = null)
    {
        if (owner == null || fullW <= 0 || fullH <= 0 || rw <= 0 || rh <= 0) return null;
        if (rx < 0) rx = 0;
        if (ry < 0) ry = 0;
        if (rx >= fullW || ry >= fullH) return null;
        if (rw > fullW - rx) rw = fullW - rx;
        if (rh > fullH - ry) rh = fullH - ry;

        long bytes = (long)rw * rh * 4;
        if (bytes <= 0 || bytes > int.MaxValue) return null;

        lock (Gate)
        {
            IntPtr doc = owner.Handle;      // 锁里再查（同上：补丁 worker 和关文档是两条线程）
            if (doc == IntPtr.Zero) return null;
            // 复用的那块可能比这次需要的**大**（上一次是别的大小）：长度够就直接用，
            // 只写前 rw×rh 那块，多出来的尾巴不读也不写。
            var buf = reuse != null && reuse.LongLength >= bytes ? reuse : new byte[(int)bytes];

            fixed (byte* p = buf)
            {
                IntPtr bitmap = FPDFBitmap_CreateEx(rw, rh, FPDFBitmap_BGRA, (IntPtr)p, rw * 4);
                if (bitmap == IntPtr.Zero) return null;
                try
                {
                    FPDFBitmap_FillRect(bitmap, 0, 0, rw, rh, White);
                    IntPtr page = FPDF_LoadPage(doc, index);
                    if (page == IntPtr.Zero) return null;
                    try
                    {
                        FPDF_RenderPageBitmap(bitmap, page, -rx, -ry, fullW, fullH, 0, (int)FPDF_ANNOT);
                    }
                    finally { FPDF_ClosePage(page); }
                }
                finally { FPDFBitmap_Destroy(bitmap); }
            }
            return buf;
        }
    }
}

/// <summary>
/// 一份打开的 PDF：页数 + 每页尺寸（点）+ 按需渲染。
/// 生命周期跟着"当前文档"走（<c>InkEngine.CloseDocument</c> 里 Dispose）。
/// </summary>
internal sealed class PdfiumDoc : IDisposable
{
    private IntPtr _doc;
    private readonly float[] _w, _h;
    private byte[] _snapshotBytes;
    private GCHandle _snapshotPin;

    public int PageCount { get; }

    internal PdfiumDoc(IntPtr doc, int pageCount, byte[] snapshotBytes = null,
                       GCHandle snapshotPin = default)
    {
        _doc = doc;
        PageCount = pageCount;
        _w = new float[pageCount];
        _h = new float[pageCount];
        _snapshotBytes = snapshotBytes;
        _snapshotPin = snapshotPin;
    }

    /// <summary>
    /// 原生句柄（0 = 已经关了）。⚠ **只在 <see cref="Pdfium.Gate"/> 里读**：
    /// 锁外读到非 0 不代表下一秒还非 0——关文档那条线程随时会把它关掉。
    /// </summary>
    internal IntPtr Handle => _doc;

    /// <summary>页尺寸（点，1pt = 1/72 英寸）。读不到就给 A4 兜底。</summary>
    public (float W, float H) Size(int index)
    {
        if (index < 0 || index >= PageCount) return (595f, 842f);
        if (_w[index] <= 0.5f)
        {
            if (!Pdfium.PageSize(this, index, out float w, out float h) || w < 0.5f || h < 0.5f)
            {
                w = 595f; h = 842f;
            }
            _w[index] = w;
            _h[index] = h;
        }
        return (_w[index], _h[index]);
    }

    public byte[] RenderPage(int index, int outW, int outH)
        => Pdfium.Render(this, index, outW, outH);

    /// <summary>读内嵌附件（B 方案：导出 PDF 里的 InkTeach 笔记包）。没有就返回 false。</summary>
    public bool TryReadAttachment(string name, out byte[] data)
        => Pdfium.ReadAttachment(this, name, out data);

    /// <summary>读一份 PDF 文档元信息（Creator / Producer / ModDate…）。读不到返回 false。</summary>
    public bool TryGetMetaText(string tag, out string value)
        => Pdfium.ReadMetaText(this, tag, out value);

    /// <summary>
    /// 渲第 <paramref name="index"/> 页的一块区域（设备像素；见 <see cref="Pdfium.RenderRegion"/>）。
    /// 高清补丁只走这一条——整页 200% 重渲是 143MB，而这里通常只有一块屏。
    /// <paramref name="reuse"/> = 调用方自带的缓冲（够长就原地写，见同一方法的说明）。
    /// </summary>
    public byte[] RenderRegion(int index, int fullW, int fullH, int rx, int ry, int rw, int rh,
                               byte[] reuse = null)
        => Pdfium.RenderRegion(this, index, fullW, fullH, rx, ry, rw, rh, reuse);

    /// <summary>
    /// 关文档。**锁里把句柄摘掉、再在同一把锁里关**：
    /// 渲染线程可能正拿着它渲（它整段都在锁里），这里等它出来；
    /// 摘掉之后新来的渲染在锁里查到 0 就直接返回 null，不会碰已释放的文档。
    /// </summary>
    public void Dispose()
    {
        IntPtr doc;
        GCHandle pin;
        lock (Pdfium.Gate)
        {
            if (_doc == IntPtr.Zero) return;
            doc = _doc;
            _doc = IntPtr.Zero;
            pin = _snapshotPin;
            _snapshotPin = default;
        }
        // 顺序硬约束：PDFium 必须先释放文档句柄，之后才允许解除内存缓冲的固定。
        Pdfium.CloseDoc(doc);
        if (pin.IsAllocated) pin.Free();
        if (_snapshotBytes != null) _snapshotBytes = null;
    }
}
