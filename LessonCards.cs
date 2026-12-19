using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ReviewDesk
{
    public class Flash
    {
        public string Q { get; set; }
        public string A { get; set; }
    }

    internal static class LessonCards
    {
        const int MaxBytes = 256 * 1024, MaxCount = 300, MaxQ = 500, MaxA = 800;

        static Flash Card(string q, string a)
        {
            return new Flash { Q = q, A = a ?? "" };
        }

        // Return fresh cards so editing an imported deck never mutates the defaults.
        internal static List<Flash> BuiltIn(string subject)
        {
            switch ((subject ?? "").Trim())
            {
                case "数据结构":
                    return new List<Flash> {
                        Card("单链表中，在结点 p 后插入新结点 s。写出两次赋值的顺序。", "s->next = p->next; 再写 p->next = s; 先保存原后继。"),
                        Card("画出 1 → 2 → 3。反转单链表时，改 cur->next 前要保存什么？", "先写 auto next = cur->next; 否则可能找不到剩余链表。"),
                        Card("递增数组中二分查找第一个不小于 x 的位置。区间为 [l, r)，若 a[mid] < x，怎么改边界？", "l = mid + 1; 已排除 mid 及其左侧。"),
                        Card("循环队列容量为 8，保留一格判满。front 为 6，rear 为 2，分别指向队首和下次入队位置。现有几个元素？", "4 个。按下标 6、7、0、1 依次画出。"),
                        Card("栈依次执行 push(2)、push(5)、pop()、push(8)。写出从栈顶到栈底的顺序。", "8、2。5 已出栈。"),
                        Card("二叉树的先序为 ABDCE，中序为 DBAEC，结点互异。画树并写出后序。", "DBECA。根为 A，左子树根为 B，右子树根为 C。"),
                        Card("二叉堆从下标 0 存储。下标为 5 的结点，父结点和左右孩子的下标分别是多少？假设均存在。", "父结点 2，左孩子 11，右孩子 12。"),
                        Card("无权图做 BFS 时，通常在入队还是出队时标记已访问？为什么？", "首次入队时标记，避免同一结点被多个前驱重复加入。"),
                        Card("数组 [5, 2, 4, 1] 做升序直接插入排序。将 4 插入已有序段后，整个数组是什么？", "[2, 4, 5, 1]。此时有序段长度为 3。"),
                        Card("升序归并时，两段的当前元素等值。要保持稳定，先取哪一段？写出比较符号。", "先取左段，判断可写成 a[i] <= a[j]。")
                    };
                case "大学物理":
                    return new List<Flash> {
                        Card("沿匀强电场方向从 A 到 B 移动一个负电荷。电势和电势能各怎样变化？", "电势下降，负电荷的电势能上升，电场力做负功。"),
                        Card("一只带正电的粒子向右飞入垂直纸面向里的匀强磁场。画出初始磁场力方向。", "竖直向上。用右手判断速度与磁场的叉积。"),
                        Card("磁场垂直纸面向里且正在增强。纸面内的闭合导线环中，感应电流方向如何？", "逆时针。感应电流产生向外的磁场，阻碍向里的磁通量增加。"),
                        Card("竖直上抛，忽略空气阻力，取向上为正。最高点的速度和加速度各是多少？", "速度为 0，加速度为 −g。最高点仍受重力。"),
                        Card("简谐振子刚到最右端，取向右为正。速度、加速度各是什么符号？", "速度为 0，加速度为负，指向平衡位置。"),
                        Card("气体吸热 80 J，同时对外做功 30 J。内能变化多少？", "增加 50 J。把对外做功取正时，内能变化等于吸热减去对外做功。"),
                        Card("两列同频、初相相同的相干光，光程差为 1.5 个真空波长。叠加后是亮纹还是暗纹？", "暗纹。相位差为 3π，发生相消干涉。"),
                        Card("真空中两个静止点电荷之间的距离变成原来的 3 倍，电荷量不变。相互作用力大小变为多少？", "原来的 1/9。库仑力大小与距离的平方成反比。"),
                        Card("质点做匀速圆周运动。画出一点的速度和加速度箭头，并判断合力的瞬时功率。", "速度沿切线，加速度朝圆心。二者垂直，合力瞬时功率为 0。"),
                        Card("一列波沿 x 轴正向传播，原点的振动为 cos(ωt)。写某点的相位时，kx 前取什么符号？", "负号。相位可写为 ωt − kx，其中 k 为正波数。")
                    };
                case "数理方法":
                    return new List<Flash> {
                        Card("写出复数 1 − i 的模和主辐角，主辐角取在 (−π, π]。", "模为 √2，主辐角为 −π/4。先定位到第四象限。"),
                        Card("令 z = x + iy。把 z² 拆成实部 u 和虚部 v，再检查 u 对 x 的偏导与 v 对 y 的偏导。", "u = x² − y²，v = 2xy。两个偏导都为 2x。"),
                        Card("函数 (2z + 1) / (z − 3) 在 z = 3 处是几阶极点？留数是多少？", "一阶极点。乘以 z − 3 再令 z 趋于 3，得到留数 7。"),
                        Card("在 z = 0 附近展开 exp(z) / z²。哪一项决定留数？留数是多少？", "1/z 项的系数决定留数。展开从 1/z² + 1/z + 1/2 开始，留数是 1。"),
                        Card("沿单位圆逆时针积分 1/z，绕原点一周。改成顺时针，积分值怎样变化？", "逆时针为 2πi，顺时针为 −2πi。反向时积分变号。"),
                        Card("在区间 [−π, π] 上展开 f(x) = x 的傅里叶级数。哪些系数一定为零？", "常数项和所有余弦项系数都为零。原函数为奇函数。"),
                        Card("在 [0, π] 上对 sin(2x) 与 sin(3x) 的乘积积分，结果是多少？", "0。不同正整数频率的正弦函数在此区间上正交。"),
                        Card("一根弦两端固定在 x = 0 和 x = L。画出第二阶驻波振型，弦内部有几个波节？", "1 个，在 x = L/2。两个半波方向相反。"),
                        Card("对一维热传导方程和一维弦振动方程分别按时间求解。通常各需要几个初始条件？", "热传导要 1 个初温分布。弦振动要 2 个，即初位移和初速度分布。"),
                        Card("把整条实轴上的 x²δ(x − 3) 积分。结果由哪个点决定？", "由 x = 3 决定。利用 δ 函数的抽样性质，积分为 9。")
                    };
                case "理论力学":
                    return new List<Flash> {
                        Card("水平杆左端为 O。杆上距 O 两米处受竖直向下的 3 N 力。取逆时针为正，写出对 O 的力矩。", "−6 N·m。力使杆顺时针转动。"),
                        Card("画出平面问题中一个理想固定铰支座的约束反力。共有几个独立未知量？", "两个，常取水平和竖直反力分量。理想铰支座不传递约束力偶。"),
                        Card("不计自重的水平简支梁，跨中受竖直向下的 10 N 集中力。两端竖直反力各是多少？", "各为 5 N，方向向上。先对一端取矩，再列竖直力平衡。"),
                        Card("两个大小均为 4 N 的平行反向力构成力偶，两作用线相距 0.5 m。求合力和力偶矩大小。", "合力为 0，力偶矩大小为 2 N·m。"),
                        Card("光滑水平面上有一滑块。画出接触面的约束力，指出它能否提供水平分量。", "支持力垂直于水平面，竖直向上。光滑接触面不能提供水平分量。"),
                        Card("刚性圆轮在静止水平地面上向右纯滚动，轮心速度为 v。画出轮顶和接触点的瞬时速度。", "轮顶向右，速率为 2v。轮上接触点的瞬时速度为 0。"),
                        Card("一根刚杆在平面内运动。两端点的相对速度与杆轴线是什么关系？", "相对速度沿杆方向的分量为 0。若非零，它与杆轴线垂直。"),
                        Card("质点沿半径 2 m 的圆弧运动，某瞬间速率 4 m/s。法向加速度多大，指向哪里？", "8 m/s²，指向圆心。用速率的平方除以曲率半径。"),
                        Card("一根无重直杆仅在两端受到两个非零力且处于平衡。画出这两个力的作用线和方向。", "两力等大、反向、共线，作用线通过两端点。"),
                        Card("匀质细杆长 L、质量 m。已知垂直杆且过中点的轴上转动惯量为 mL²/12，平移到端点后是多少？", "mL²/3。平行轴定理给出的增量为 m(L/2)²。")
                    };
                case "电工学":
                    return new List<Flash> {
                        Card("一个结点有 3 A 和 2 A 流入，另有 4 A 流出。仅剩的一条支路电流大小和方向如何？", "1 A，流出。流入总电流等于流出总电流。"),
                        Card("两个电阻 3 Ω 和 6 Ω 并联，端电压为 6 V。标出各支路电流及总电流。", "3 Ω 支路为 2 A，6 Ω 支路为 1 A，总电流为 3 A。"),
                        Card("某元件正端流入 2 A，正端电势比负端高 5 V。它吸收还是发出功率？多大？", "吸收 10 W。电流从电压正端流入，采用关联参考方向。"),
                        Card("理想电容和理想电感在直流稳态下分别等效为什么？画两个简图。", "电容等效为开路，电感等效为短路。"),
                        Card("换路时若无冲激电流或冲激电压，电容和电感各有什么量不能突变？", "电容电压和电感电流连续。"),
                        Card("纯电容接正弦交流源，按关联参考方向画电压和电流相量。谁超前，超前多少？", "电流超前电压 90°。以电压为水平正向时，电流相量竖直向上。"),
                        Card("正弦电压峰值为 100√2 V，且不含直流分量。有效值是多少？", "100 V。正弦量的有效值等于峰值除以 √2。"),
                        Card("交流频率加倍，电感和电容的数值不变。感抗与容抗的绝对值分别如何变化？", "感抗变为 2 倍，容抗的绝对值变为一半。"),
                        Card("一个串联 RC 电路，R = 2 kΩ，C = 10 μF。算出时间常数并换成毫秒。", "20 ms。把电阻换成 2000 Ω，再乘以 0.00001 F。"),
                        Card("单相正弦交流电路，电压和电流有效值分别为 220 V、2 A，功率因数为 0.8。有功功率多大？", "352 W。用两个有效值的乘积乘以功率因数。")
                    };
                case "近代史":
                    return new List<Flash> {
                        Card("哪一事件通常被视为中国近代史的开端？ A. 鸦片战争 B. 甲午战争 C. 辛亥革命", "A。1840 年鸦片战争爆发。"),
                        Card("1842 年清政府与英国签订了哪一条约？ A.《马关条约》 B.《南京条约》 C.《辛丑条约》", "B。《南京条约》签于第一次鸦片战争结束时。"),
                        Card("甲午战争后，中日双方在 1895 年签订了哪一条约？ A.《北京条约》 B.《南京条约》 C.《马关条约》", "C。《马关条约》签于 1895 年 4 月。"),
                        Card("1905 年孙中山等人在日本成立的革命组织是哪一个？ A. 兴中会 B. 中国同盟会 C. 维新派", "B。中国同盟会成立于日本东京。"),
                        Card("哪一事件推翻清王朝统治，结束了中国的君主专制制度？ A. 辛亥革命 B. 戊戌变法 C. 五四运动", "A。辛亥革命发生于 1911 年，中华民国于次年成立。"),
                        Card("新文化运动兴起、辛亥革命、五四运动三者中，哪件发生在中间？ A. 辛亥革命 B. 五四运动 C. 新文化运动兴起", "C。按时间排列是 1911 年、1915 年、1919 年。"),
                        Card("五四运动爆发的直接导火索是什么？ A. 甲午战败 B. 巴黎和会中国外交失败 C. 九一八事变", "B。巴黎和会对山东问题的处理引发抗议。"),
                        Card("哪一事件标志着中国新民主主义革命的开端？ A. 五四运动 B. 洋务运动 C. 中国共产党成立", "A。五四运动发生于 1919 年，中国共产党成立于 1921 年。"),
                        Card("九一八事变与七七事变，何者标志着中国全民族抗战的开始？ A. 九一八事变 B. 七七事变", "B。九一八事变发生于 1931 年，七七事变发生于 1937 年。"),
                        Card("下列哪一件事发生最早？ A. 中国共产党成立 B. 中华民国成立 C. 中华人民共和国成立", "B。三者分别发生于 1921 年、1912 年和 1949 年。")
                    };
                default:
                    return new List<Flash> {
                        Card("先写下你刚才最不确定的一步，等回答后只核对这一步。", ""),
                        Card("把手机留在原处，喝一口水，抬头看远处 20 秒。", ""),
                        Card("在纸上写一个你想让下一题改变的条件，猜猜结果会怎么变。", "")
                    };
            }
        }

        internal static List<Flash> ReadFile(string path)
        {
            try
            {
                if (String.IsNullOrWhiteSpace(path)) throw new InvalidDataException("请选择闪卡文件。");
                string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
                if (ext != ".json" && ext != ".md" && ext != ".markdown")
                    throw new InvalidDataException("请选择 .json 或 .md 格式的闪卡文件。");
                byte[] bytes;
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (!file.CanSeek || file.Length > MaxBytes) throw new InvalidDataException("请把闪卡文件拆成每份不超过 256 KB 的文件。");
                    bytes = new byte[(int)file.Length];
                    int offset = 0;
                    while (offset < bytes.Length)
                    {
                        int n = file.Read(bytes, offset, bytes.Length - offset);
                        if (n <= 0) throw new InvalidDataException("文件读取不完整，请保存后再导入。");
                        offset += n;
                    }
                }
                string text = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF').Trim();
                var result = new List<Flash>();
                if (text.Length > 0)
                {
                    if (ext == ".json") ReadJson(text, result);
                    else ReadMarkdown(text, result);
                }
                if (result.Count == 0) throw new InvalidDataException("没有找到闪卡，请检查文件内容。");
                return result;
            }
            catch (InvalidDataException) { throw; }
            catch (DecoderFallbackException) { throw new InvalidDataException("文件编码不正确，请另存为 UTF-8 后再试。"); }
            catch (Exception ex)
            {
                if (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException ||
                    ex is ArgumentException || ex is NotSupportedException)
                    throw new InvalidDataException("无法读取闪卡，检查文件是否存在、是否可读。");
                throw;
            }
        }

        static string Clean(string raw)
        {
            // Free text only. Neither markdown nor code is rendered or executed.
            string value = (raw ?? "").Replace("\r","").Replace("\t","    ").Trim();
            if (Regex.IsMatch(value.Replace("\n",""), @"[\p{Cc}\u202A-\u202E\u2066-\u2069]"))
                throw new InvalidDataException("闪卡中有不可显示的控制字符，请删除后再试。");
            return value;
        }

        static void Add(List<Flash> dest, string q, string a, string at)
        {
            if (dest.Count >= MaxCount) throw new InvalidDataException("每次最多导入 300 张卡，请拆分文件。");
            q = Clean(q);
            a = Clean(a);
            if (q.Length == 0) throw new InvalidDataException(at + "缺少题目。");
            if (q.Length > MaxQ) throw new InvalidDataException(at + "题目超过 500 字，请缩短。");
            if (a.Length > MaxA) throw new InvalidDataException(at + "答案超过 800 字，请缩短。");
            dest.Add(Card(q, a));
        }

        static object Field(IDictionary<string, object> item, params string[] keys)
        {
            foreach (string key in keys)
                foreach (var pair in item)
                    if (String.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase)) return pair.Value;
            return null;
        }

        static void ReadJson(string text, List<Flash> result)
        {
            object root;
            try
            {
                // No type resolver, converter, script evaluation or external references.
                root = new JavaScriptSerializer { MaxJsonLength = MaxBytes, RecursionLimit = 12 }.DeserializeObject(text);
            }
            catch (Exception)
            {
                throw new InvalidDataException("JSON 格式有误。请参考示例检查引号、括号和逗号。");
            }
            var dict = root as IDictionary<string, object>;
            if (dict != null)
            {
                var list = Field(dict, "cards", "闪卡");
                root = list ?? new object[] { dict };
            }
            var items = root as object[];
            if (items == null) throw new InvalidDataException("JSON 请使用闪卡数组，每张填 q 和可选的 a。");
            foreach (object item in items)
            {
                string at = "第 " + (result.Count + 1) + " 张卡";
                if (item is string) { Add(result, (string)item, "", at); continue; }
                var row = item as IDictionary<string, object>;
                if (row == null) throw new InvalidDataException(at + "格式有误，请用 q 和 a 字段。");
                var q = Field(row, "q", "question", "front", "题目", "问题", "问");
                var a = Field(row, "a", "answer", "back", "答案", "答");
                if (!(q is string) || (a != null && !(a is string)))
                    throw new InvalidDataException(at + "请把题目 q 和答案 a 写成带引号的文本。");
                Add(result, (string)q, (string)a, at);
            }
        }

        static void ReadMarkdown(string text, List<Flash> result)
        {
            string held = null, heldAt = null;
            int lineNo = 0;
            using (var reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    lineNo++;
                    string at = "第 " + lineNo + " 行";
                    string s = line.Trim();
                    if (s.Length == 0 || Regex.IsMatch(s, @"^#{1,6}(?:\s|$)") || s == "---" || s == "***") continue;
                    var bullet = Regex.Match(s, @"^(?:[-*+]|\d+[.)、])\s+");
                    if (bullet.Success) s = s.Substring(bullet.Length).Trim();
                    var answer = Regex.Match(s, @"^(?:[Aa]|答|答案)\s*[:：]\s*");
                    if (answer.Success && !s.StartsWith("A::", StringComparison.OrdinalIgnoreCase))
                    {
                        if (held == null) throw new InvalidDataException(at + "找到答案，但上一行没有题目。");
                        Add(result, held, s.Substring(answer.Length), heldAt);
                        held = heldAt = null;
                        continue;
                    }
                    if (held != null)
                    {
                        Add(result, held, "", heldAt);
                        held = heldAt = null;
                    }
                    var prefix = Regex.Match(s, @"^(?:[Qq]|问|问题)\s*[:：](?![:：])\s*");
                    if (prefix.Success) s = s.Substring(prefix.Length);
                    // Prefer a spaced separator, preserving C++ expressions such as std::vector.
                    Match sep = Regex.Match(s, @"\s+(?:::|：：)\s+");
                    if (!sep.Success) sep = Regex.Match(s, @"(?<![a-zA-Z_0-9])::|：：|::(?![a-zA-Z_0-9])");
                    if (sep.Success)
                        Add(result, s.Substring(0, sep.Index), s.Substring(sep.Index + sep.Length), at);
                    else if (prefix.Success || bullet.Success)
                    {
                        held = s;
                        heldAt = at;
                    }
                    else throw new InvalidDataException(at + "请使用「- 题目 :: 答案」或「问：题目」的格式。");
                }
                if (held != null) Add(result, held, "", heldAt);
            }
        }
    }
}

