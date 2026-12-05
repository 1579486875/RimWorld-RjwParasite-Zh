// ==========================================================================
// 【寄生虫汉化补全】把「感染来源」后面那段英文换成中文
// ==========================================================================
//
// 【症状】    寄生虫的健康状态提示框里显示「感染来源：before it arrived (generated with it)（0秒前）」
//             前半句是中文（走 Keyed），冒号后面那截永远是英文，XML 怎么改都不变。
//
// 【根因】    反编译 rjwparasite.HediffComp_InfectionSource.Describe()（RimJobWorldparasite.dll）：
//
//                 return "RJW_ParasiteCaughtFromAgo".Translate(source, 时间);
//
//             source 是**纯数据字符串**，由 parasite_spreader 各处直接传进来，从未过 Translator：
//                 spawn_with()      -> "before it arrived (generated with it)"
//                 on_ingest()       -> "willingly letting it in"
//                 TryAttackGroup()  -> "an attack by " + attacker.LabelShort
//                 DescribeSource()  -> route 以 "sex" 开头时 "sex with " + source，
//                                      否则把 "the environment (sex)" 换成 "filth during sex"
//             所以这是 DLL 里的硬编码，XML 翻译层碰不到。
//
// 【修法】    给 Describe() 挂 Postfix，改它的返回值：把结果里出现的英文来源短语逐个换成中文。
//             为什么不在 Describe 之前拦 source：
//               · source 有 7 个调用点、还会被外部模组通过 ParasiteApi.Infect 传进来，
//                 逐个改 ldstr 既漏又脆；
//               · 而 Describe() 是**唯一**输出口，在这里收敛最稳。
//             为什么用 Postfix 改 __result 而不是 Transpiler：
//               · 只是字符串替换，不需要动 IL；Transpiler 反而更容易被作者改实现打崩。
//
// 【自动让路】 目标类型/方法都用 AccessTools 探测，找不到就记一条日志然后跳过；
//             方法签名变了也只是不再替换，不会刷红字、不影响游戏。
// ==========================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace GNH.RjwParasiteZh
{
    /// <summary>
    /// 加载入口。
    ///
    /// ⚠ 2026-12-05 从 <c>[StaticConstructorOnStartup]</c> 改成 <c>Mod</c> 子类构造函数。
    ///
    /// 为什么换（与 Allure 汉化补丁同一次发现）：
    ///   原来那种写法在本机 1.7 上**实测不执行** ——
    ///   dll 已加载、没有任何加载错误，但日志里连一条 <c>[寄生虫汉化]</c> 都没有
    ///   （连「没找到 Describe」那条 Message 都没打，说明整个静态构造根本没跑）。
    ///   同期 GNH 本地修复合集的 <c>Mod</c> 构造函数里 15 个补丁类全部装好，
    ///   所以换同一个入口。
    ///
    /// ⚠ 2026-12-06 订正：上面那句「静态构造在 1.7 上不执行」下得太绝对。
    ///   实测 `Mods\` 下有 822 个 `.cs` 在用 `[StaticConstructorOnStartup]`（NMM / RJW 系 /
    ///   Performance Fish / HAR 自己……），如果它真不执行，整个游戏都是废的。
    ///   反编译 `Verse.GenTypes.AllActiveAssemblies` 确认它会遍历每个已加载模组的 assembly，
    ///   而 `ModAssemblyHandler.ReloadAll` 每加载一个就 `GenTypes.ClearCache()`。
    ///   ⇒ **特性整体是工作的**。这个 dll 当时为什么不跑，**原因没完全定位**，
    ///   最可能是 `AllTypesWithAttribute&lt;TAttr&gt;()` 的 `cachedTypesWithAttribute` 缓存问题
    ///   （`CallAll()` 只调一次，不重扫）。
    ///   **修法保留（Mod 子类确实有效），结论收窄。**
    ///
    /// 守卫：<c>Mod</c> 构造函数不像静态构造那样受 CLR「只执行一次」保护 ——
    /// 构造函数抛异常后会被重试，而 Harmony 补丁是叠加的，重试会在同一方法上再套一层
    /// Postfix。所以必须有静态标志。
    /// </summary>
    public class ParasiteZhMod : Mod
    {
        private static bool installed;

        public ParasiteZhMod(ModContentPack content) : base(content)
        {
            if (installed)
            {
                return;
            }
            installed = true;

            try
            {
                var harmony = new Harmony("gnh.cn.cys.rjwparasite.zh");
                var describe = AccessTools.Method("rjwparasite.HediffComp_InfectionSource:Describe", null, null);
                if (describe == null)
                {
                    // 作者改了方法名/挪了类，或者模组没装 —— 两种都不该报错
                    Log.Message("[寄生虫汉化] 没找到 HediffComp_InfectionSource.Describe，感染来源短语保持英文。");
                    return;
                }

                harmony.Patch(describe, null,
                              new HarmonyMethod(typeof(SourceText), nameof(SourceText.Describe_Postfix)));
                Log.Message("[寄生虫汉化] 感染来源短语已接管（Describe Postfix）。");
            }
            catch (Exception ex)
            {
                // 不吞异常：补丁失败只会让那半句继续显示英文，不该连带影响游戏
                Log.Warning("[寄生虫汉化] 初始化失败（感染来源短语会保持英文）：" + ex.Message);
            }
        }
    }

    /// <summary>把 Describe() 结果里的英文来源短语换成中文。</summary>
    public static class SourceText
    {
        /// <summary>
        /// 固定短语：整句精确替换。
        /// 键取自反编译 parasite_spreader 的各调用点，见文件头。
        /// </summary>
        private static readonly Dictionary<string, string> Exact = new Dictionary<string, string>
        {
            { "before it arrived (generated with it)", "随生成而来" },
            { "willingly letting it in", "主动吞入" },
            { "an insect", "一只虫" },
            { "sex with an insect", "与一只虫交配" },
            { "filth during sex", "性行为中的污秽" },
            { "the environment (sex)", "性行为中的污秽" },
        };

        /// <summary>
        /// 前缀短语：后接名字，需要保留名字本身。
        /// 顺序有讲究 —— 长的放前面，否则 "an attack by " 会被更短的规则抢走。
        /// </summary>
        private static readonly KeyValuePair<string, string>[] Prefixes =
        {
            new KeyValuePair<string, string>("an attack by ", "遭{0}袭击"),
            new KeyValuePair<string, string>("sex with ", "与{0}交配"),
        };

        public static void Describe_Postfix(ref string __result)
        {
            if (string.IsNullOrEmpty(__result)) return;
            __result = Translate(__result);
        }

        /// <summary>
        /// 把一句话里出现的英文来源短语换成中文。
        /// 注意 Describe() 的返回形如「感染来源：{来源}（{时间}前）」，
        /// 所以不能整句匹配，只能逐段替换。
        /// </summary>
        public static string Translate(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            // ① 先处理「前缀 + 名字」的形式，避免名字里的词被后面的规则误伤
            foreach (var kv in Prefixes)
            {
                int at = text.IndexOf(kv.Key, StringComparison.Ordinal);
                while (at >= 0)
                {
                    int start = at + kv.Key.Length;
                    int end = FindNameEnd(text, start);
                    if (end <= start) break;      // 后面没名字，交给下面的精确匹配
                    string name = text.Substring(start, end - start);
                    text = text.Substring(0, at)
                         + string.Format(kv.Value, name)
                         + text.Substring(end);
                    at = text.IndexOf(kv.Key, StringComparison.Ordinal);
                }
            }

            // ② 再处理整句固定短语
            foreach (var kv in Exact)
            {
                if (text.Contains(kv.Key))
                    text = text.Replace(kv.Key, kv.Value);
            }

            return text;
        }

        /// <summary>
        /// 从 start 开始找「名字」在哪里结束。
        /// 终点是这些分隔符之一（Describe 用中文全角括号包时间，所以要把它们都算上）：
        ///   （ ） ( ) ， , 。 ； ; 换行 结束
        /// 找不到分隔符就取到字符串末尾。
        /// </summary>
        private static int FindNameEnd(string text, int start)
        {
            for (int i = start; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '（' || c == '）' || c == '(' || c == ')'
                    || c == '，' || c == ',' || c == '。' || c == '；' || c == ';'
                    || c == '\n' || c == '\r')
                    return i;
            }
            return text.Length;
        }
    }
}
