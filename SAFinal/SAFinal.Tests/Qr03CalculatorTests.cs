using SAFinal.Server.Models;
using SAFinal.Server.Services;
using SAFinal.Server.Services.Common;
using SAFinal.Server.Services.Progress;
using SAFinal.Tests.Support;
using Xunit;
using S = SAFinal.Server.Services.Progress.JudgeStates;

namespace SAFinal.Tests;

/// <summary>
/// QR-03：112、113、114、115 各 5 組固定測試資料（共 20 組）＋人工依科目表算出的期望值。
/// 算式寫在每組資料旁；規則數字取自 curriculum-im.json（總 128、管院必修 12、系必修 49、
/// 112／113 系選修 39＝本系 27＋他系上限 12、通識 28；114／115 系選修 43＝31＋12、通識 24）。
/// 通識學分來自全校共同頁的紀錄（Scn.Ge／Core／Div／English／Item），修課紀錄不產生通識學分
/// （QR-03 依 change restructure-university-common-requirements 重做）。
/// </summary>
public class Qr03CalculatorTests
{
    private const string Cr = CreditCategories.CollegeRequired;
    private const string Dr = CreditCategories.DeptRequired;
    private const string De = CreditCategories.DeptElective;
    private const string Ge = CreditCategories.GeneralEd;

    public sealed record Expect(
        decimal College, decimal Dept, decimal Elective, decimal Gen,
        decimal TotalConfirmed, decimal TotalMissing, decimal TotalPending, decimal TotalInProgress,
        decimal InDept, decimal Other,
        string[] States,                 // 管院必修、系必修、系選修、通識
        string[] SubStates,              // 本系選修至少、他系選修承認
        int UncatNotCounted, int UncatPending,
        decimal ElecNotCountedCredits = 0, int DeptNotCountedItems = 0, string? OtherNote = null);

    public sealed record Case(string Name, int Year, Action<Scn> Build, Expect Expected)
    {
        public override string ToString() => Name;
    }

    private const string ND = S.NotDone, D = S.Done, P = S.Pending;

    public static IEnumerable<object[]> Cases() => AllCases().Select(c => new object[] { c });

    private static IEnumerable<Case> AllCases()
    {
        // ───────────── 112 ─────────────

        // 112-A 大一新生。
        // 管院必修：統計學(1)3＋人工智慧語言3＋會計學(1)3＝9
        // 系必修：計算機概論3＋程式設計(1)4＋微積分3＋程式設計(2)4＋統計學(2)3＝17
        // 通識 2（全校共同頁：基礎英文（A）已通過）；體育 2 筆 0 學分 → 不採計、列在 uncategorized.notCounted
        // 總計 9＋17＋0＋2＝28，尚缺 128－28＝100
        yield return new("112-A 大一新生", 112, s => s
            .Add("計算機概論", "112-1").Add("程式設計(1)", "112-1").Add("微積分", "112-1")
            .Add("統計學(1)", "112-1").Add("人工智慧語言與產業應用", "112-1")
            .Add("會計學(1)", "112-2").Add("程式設計(2)", "112-2").Add("統計學(2)", "112-2")
            .English(CommonStatus.Passed, "english_a")
            .Ext("體育(一)", 0, "112-1", DeclaredCategory.PhysicalEd).Ext("體育(二)", 0, "112-2", DeclaredCategory.PhysicalEd),
            new(9, 17, 0, 2, 28, 100, 0, 0, 0, 0, [ND, ND, ND, ND], [ND, ND], UncatNotCounted: 2, UncatPending: 0));

        // 112-B T-03：他系 3＋3＋3＋3＋3＝15 → 承認 12（A～D），E 超過；加 0.5 學分系選修；通識 2 不進他系
        // 系選修＝0.5＋12＝12.5；通識 2；總計 14.5，尚缺 113.5；超過上限的 E 3 學分列入 notCounted
        yield return new("112-B 他系15承認12＋0.5", 112, s => s
            .Ext("他系A", 3, "112-1", DeclaredCategory.OtherDept).Ext("他系B", 3, "112-1", DeclaredCategory.OtherDept)
            .Ext("他系C", 3, "112-2", DeclaredCategory.OtherDept).Ext("他系D", 3, "112-2", DeclaredCategory.OtherDept)
            .Ext("他系E", 3, "113-1", DeclaredCategory.OtherDept)
            .Add("醫療資訊交換實務", "112-2")
            .English(CommonStatus.Passed, "english_a"),
            new(0, 0, 12.5m, 2, 14.5m, 113.5m, 0, 0, 0.5m, 12, [ND, ND, ND, ND], [ND, D], 0, 0,
                ElecNotCountedCredits: 3, OtherNote: "已修 15，最多承認 12"));

        // 112-C 重修：微積分未通過(112-1)再通過(112-2)→採計 3；程式設計(1) 通過兩次(112-1、113-1)→只算 112-1 的 4、第二筆待確認 4；
        // 資料結構修習中 3；管理學尚未確認 3
        // 系必修已確認＝3＋4＝7；待確認＝4＋3＝7；修習中 3；未通過的微積分列 notCounted(1 筆)
        // 總計 7，尚缺 121
        yield return new("112-C 重修與修習中", 112, s => s
            .Add("微積分", "112-1", CourseStatus.Failed).Add("微積分", "112-2")
            .Add("程式設計(1)", "112-1").Add("程式設計(1)", "113-1")
            .Add("資料結構", "113-1", CourseStatus.InProgress).Add("管理學", "113-1", CourseStatus.Unconfirmed),
            new(0, 7, 0, 0, 7, 121, 7, 3, 0, 0, [ND, ND, ND, ND], [ND, ND], 0, 0, DeptNotCountedItems: 1));

        // 112-D 尚未確認與未分類：電子商務、校外實習尚未確認（各 3 → 待確認 6）；行銷管理通過 3；他系 0.5 通過；
        // 改版前宣告「其他」2 學分 → 舊類別，列入 uncategorized.notCounted（不計入畢業學分），不再是待確認
        // 系選修＝3＋0.5＝3.5；總計 3.5，尚缺 124.5；待確認 6
        yield return new("112-D 尚未確認與舊類別", 112, s => s
            .Add("電子商務", "112-2", CourseStatus.Unconfirmed).Add("行銷管理", "112-2").Add("校外實習", "113-1", CourseStatus.Unconfirmed)
            .Ext("他系X", 0.5m, "113-1", DeclaredCategory.OtherDept).Ext("雜項", 2, "113-1", DeclaredCategory.Other),
            new(0, 0, 3.5m, 0, 3.5m, 124.5m, 6, 0, 3, 0.5m, [ND, ND, ND, ND], [ND, ND], 1, 0));

        // 112-E 符合畢業：必修 20 門全過＝12＋49；本系選修 9 門×3＝27；他系 4 門×3＝12；通識 14 門×2＝28
        // 通識 28＝英文 3 門×2＝6＋核心 4 門×3＝12（兩領域各 6）＋多元 5 門×2＝10（資管須修 11－1＝10；三個領域，另加運算思維抵免）
        // 系選修＝27＋12＝39；總計 12＋49＋39＋28＝128，尚缺 0，四類全部 done
        yield return new("112-E 符合畢業", 112, s =>
        {
            s.PassAllRequired("113-1");
            foreach (var n in new[] { "行銷管理", "生產與作業管理", "物聯網概論", "網路行銷", "電子商務", "財務管理", "專案管理", "知識管理", "人力資源管理" })
                s.Add(n, "113-2");
            for (var i = 1; i <= 4; i++) s.Ext($"他系{i}", 3, "114-1", DeclaredCategory.OtherDept);
            s.English(CommonStatus.Passed, "english_a", "english_b", "english_rw")
                .Core("藝術與人文思維", "核心甲").Core("藝術與人文思維", "核心乙").Core("公民與社會探究", "核心丙").Core("公民與社會探究", "核心丁")
                .Div("人文藝術", "多元1").Div("人文藝術", "多元2").Div("社會科學", "多元3").Div("自然科學", "多元4").Div("自然科學", "多元5");
        },
            new(12, 49, 39, 28, 128, 0, 0, 0, 27, 12, [D, D, D, D], [D, D], 0, 0));

        // ───────────── 113 ─────────────

        // 113-A 0.5 學分課：醫療資訊交換實務、醫療資訊系統分析、銀行金融資訊系統實務、銀行金融資訊系統分析 各 0.5＝2.0，加管理科學 3＝本系 5.0
        // 他系 3（未超過上限）；系必修：管理學3＋溝通技巧與表達2＋資料結構3＝8
        // 系選修＝5＋3＝8；總計 8＋8＝16，尚缺 112
        yield return new("113-A 0.5學分課", 113, s => s
            .Add("管理學", "113-1").Add("溝通技巧與表達", "113-1").Add("資料結構", "113-2")
            .Add("醫療資訊交換實務", "113-2").Add("醫療資訊系統分析", "113-2").Add("銀行金融資訊系統實務", "113-2").Add("銀行金融資訊系統分析", "113-2")
            .Add("管理科學", "113-2").Ext("他系甲", 3, "113-2", DeclaredCategory.OtherDept),
            new(0, 8, 8, 0, 16, 112, 0, 0, 5, 3, [ND, ND, ND, ND], [ND, ND], 0, 0));

        // 113-B 他系一門課跨過上限：3(113-1)＋3(113-1)＋3(113-2)＋2(113-2)＝11，第五門 3 學分(114-1)只承認 12－11＝1，其餘 2 學分不採計
        // 本系 數位行銷 2；通識 4（基礎英文 A、B）。系選修＝2＋12＝14；總計 14＋4＝18，尚缺 110；他系已修 14
        yield return new("113-B 他系跨過上限", 113, s => s
            .Ext("他系A", 3, "113-1", DeclaredCategory.OtherDept).Ext("他系B", 3, "113-1", DeclaredCategory.OtherDept)
            .Ext("他系C", 3, "113-2", DeclaredCategory.OtherDept).Ext("他系D", 2, "113-2", DeclaredCategory.OtherDept)
            .Ext("他系E", 3, "114-1", DeclaredCategory.OtherDept)
            .Add("數位行銷", "113-1").English(CommonStatus.Passed, "english_a", "english_b"),
            new(0, 0, 14, 4, 18, 110, 0, 0, 2, 12, [ND, ND, ND, ND], [ND, D], 0, 0,
                ElecNotCountedCredits: 2, OtherNote: "已修 14，最多承認 12"));

        // 113-C 重修與暑修：會計學(1) 113-2 與 113-S 都通過 → 最早的是 113-2（2 在 S 前），113-S 待確認 3；
        // 統計學(1) 先建 113-2 再建 113-1，仍以學期最早的 113-1 為準，113-2 待確認 3；經濟學(1) 113-1 通過 3；微積分未通過
        // 管院必修＝3＋3＋3＝9；待確認 6；總計 9，尚缺 119
        yield return new("113-C 重修與暑修學期排序", 113, s => s
            .Add("會計學(1)", "113-S").Add("會計學(1)", "113-2")
            .Add("統計學(1)", "113-2").Add("統計學(1)", "113-1")
            .Add("經濟學(1)", "113-1").Add("微積分", "113-1", CourseStatus.Failed),
            new(9, 0, 0, 0, 9, 119, 6, 0, 0, 0, [ND, ND, ND, ND], [ND, ND], 0, 0, DeptNotCountedItems: 1));

        // 113-D 各種狀態：資料結構通過 3；電腦網路、資料庫管理修習中各 3（共 6）；網頁程式設計(1) 尚未確認 3；
        // 作業系統（系選修）未通過 → notCounted 3；實用英文(一)：聽與說 2 學分屬管院共構選修（採計規則未確認）→ 待確認 2
        // 系必修已確認 3、待確認 3、修習中 6；系選修已確認 0、待確認 2
        // 總計 3，尚缺 125；待確認 3＋2＝5；修習中 6
        yield return new("113-D 各種狀態", 113, s => s
            .Add("資料結構", "113-1").Add("電腦網路", "113-2", CourseStatus.InProgress).Add("資料庫管理", "113-2", CourseStatus.InProgress)
            .Add("網頁程式設計(1)", "113-2", CourseStatus.Unconfirmed).Add("作業系統", "113-1", CourseStatus.Failed)
            .Add("實用英文(一)：聽與說", "113-1"),
            new(0, 3, 0, 0, 3, 125, 5, 6, 0, 0, [ND, ND, ND, ND], [ND, ND], 0, 0, ElecNotCountedCredits: 3));

        // 113-E 通識、體育、全民國防：體育 4 筆(0 學分)與全民國防 1 筆(2 學分)不採計 → uncategorized.notCounted 共 5；
        // 通識（全校共同頁）：基礎英文 A、B＝4＋核心 公民與社會探究 3＝7，另有多元 2 修習中；
        // 改版前宣告「其他」3 學分 → 舊類別，uncategorized.notCounted（共 6），不再待確認
        // 通識已確認 7（規則已核對，要求 28 → not_done）；總計 7，尚缺 121；待確認 0；修習中 2
        yield return new("113-E 通識體育國防", 113, s => s
            .Ext("體育(一)", 0, "113-1", DeclaredCategory.PhysicalEd).Ext("體育(二)", 0, "113-2", DeclaredCategory.PhysicalEd)
            .Ext("體育(三)", 0, "114-1", DeclaredCategory.PhysicalEd).Ext("體育(四)", 0, "114-2", DeclaredCategory.PhysicalEd)
            .Ext("全民國防", 2, "114-1", DeclaredCategory.Military)
            .English(CommonStatus.Passed, "english_a", "english_b").Core("公民與社會探究", "通識C")
            .Div("人文藝術", "通識D", 2, CommonStatus.InProgress)
            .Ext("其他課", 3, "114-2", DeclaredCategory.Other),
            new(0, 0, 0, 7, 7, 121, 0, 2, 0, 0, [ND, ND, ND, ND], [ND, ND], 6, 0));

        // ───────────── 114 ─────────────

        // 114-A 通識合計 24（資管 114）：企業概論3＋商業溝通2＋微積分3＝系必修 8；
        // 通識＝全人 1（深耕完成）＋英文 6＋核心 9（兩領域各 1 門以上）＋多元 8（資管 9－1，四門×2、三個領域）＝24 → done
        // 總計 8＋24＝32，尚缺 96
        yield return new("114-A 通識合計24", 114, s =>
        {
            s.Add("企業概論", "114-1").Add("商業溝通", "114-1").Add("微積分", "114-2");
            s.English(CommonStatus.Passed, "english_a", "english_b", "english_rw")
                .Core("藝術與人文思維", "核心甲").Core("公民與社會探究", "核心乙").Core("公民與社會探究", "核心丙")
                .Div("人文藝術", "多元1").Div("社會科學", "多元2").Div("自然科學", "多元3").Div("自然科學", "多元4");
            s.ShengengDone = true;
        },
            new(0, 8, 0, 24, 32, 96, 0, 0, 0, 0, [ND, ND, ND, D], [ND, ND], 0, 0));

        // 114-B 他系剛好 12：本系 行銷管理＋物聯網概論＋電子商務＝9；他系 4×3＝12（不超過，沒有「已修…最多承認」）
        // 系選修 21（要求 43、本系至少 31）；總計 21，尚缺 107
        yield return new("114-B 他系剛好12", 114, s =>
        {
            s.Add("行銷管理", "114-1").Add("物聯網概論", "114-1").Add("電子商務", "114-2");
            for (var i = 1; i <= 4; i++) s.Ext($"他系{i}", 3, "114-2", DeclaredCategory.OtherDept);
        },
            new(0, 0, 21, 0, 21, 107, 0, 0, 9, 12, [ND, ND, ND, ND], [ND, D], 0, 0));

        // 114-C 系選修剛好達標（含 0.5 學分課）：本系 10 門×3＝30，加 0.5＋0.5＝31（剛好本系下限 31）；他系 12
        // 系選修＝31＋12＝43 → done；總計 43，尚缺 85
        yield return new("114-C 系選修達標含0.5", 114, s =>
        {
            foreach (var n in new[] { "行銷管理", "生產與作業管理", "物聯網概論", "網路行銷", "電子商務", "財務管理", "專案管理", "知識管理", "人力資源管理", "資訊安全導論" })
                s.Add(n, "114-2");
            s.Add("醫療資訊交換實務", "114-2").Add("醫療資訊系統分析", "114-2");
            for (var i = 1; i <= 4; i++) s.Ext($"他系{i}", 3, "114-2", DeclaredCategory.OtherDept);
        },
            new(0, 0, 43, 0, 43, 85, 0, 0, 31, 12, [ND, ND, D, ND], [D, D], 0, 0));

        // 114-D 重修、修習中、尚未確認：計算機概論通過兩次(114-1、114-2)→只算 3，第二筆待確認 3；
        // 程式設計(1) 未通過(114-1) 後修習中(114-2)→修習中 4；企業概論尚未確認 3（待確認）；平台策略 3 為管院共構選修（規則未確認）→ 待確認 3
        // 系必修已確認 3、待確認 3＋3＝6、修習中 4；系選修待確認 3；總計 3，尚缺 125；待確認 9；修習中 4
        yield return new("114-D 重修修習中未確認", 114, s => s
            .Add("計算機概論", "114-1").Add("計算機概論", "114-2")
            .Add("程式設計(1)", "114-1", CourseStatus.Failed).Add("程式設計(1)", "114-2", CourseStatus.InProgress)
            .Add("企業概論", "114-2", CourseStatus.Unconfirmed).Add("平台策略", "114-2"),
            new(0, 3, 0, 0, 3, 125, 9, 4, 0, 0, [ND, ND, ND, ND], [ND, ND], 0, 0, DeptNotCountedItems: 1));

        // 114-E 他系跨過上限＋體育：他系 5(114-1)、4(114-2)、4(114-2)：5＋4＝9，最後一門 4 學分只承認 12－9＝3，其餘 1 學分不採計
        // 系選修＝12；體育 2 筆不採計；總計 12，尚缺 116
        yield return new("114-E 他系跨過上限＋體育", 114, s => s
            .Ext("他系甲", 5, "114-1", DeclaredCategory.OtherDept).Ext("他系乙", 4, "114-2", DeclaredCategory.OtherDept)
            .Ext("他系丙", 4, "114-2", DeclaredCategory.OtherDept)
            .Ext("體育(一)", 0, "114-1", DeclaredCategory.PhysicalEd).Ext("體育(二)", 0, "114-2", DeclaredCategory.PhysicalEd),
            new(0, 0, 12, 0, 12, 116, 0, 0, 0, 12, [ND, ND, ND, ND], [ND, D], 2, 0,
                ElecNotCountedCredits: 1, OtherNote: "已修 13，最多承認 12"));

        // ───────────── 115 ─────────────

        // 115-A 沒有任何修課紀錄：全部 0，總計尚缺 128；通識規則未確認 → pending
        yield return new("115-A 沒有修課紀錄", 115, _ => { },
            new(0, 0, 0, 0, 0, 128, 0, 0, 0, 0, [ND, ND, ND, ND], [ND, ND], 0, 0));

        // 115-B 0.5 不被四捨五入：本系 0.5×3＝1.5；他系 0.5×3＝1.5；通識 0.5（多元自填 0.5 學分）；系必修 資料結構 3
        // 系選修＝1.5＋1.5＝3.0；總計 3＋3＋0.5＝6.5，尚缺 121.5
        yield return new("115-B 0.5學分不四捨五入", 115, s => s
            .Add("醫療資訊交換實務", "115-1").Add("醫療資訊系統分析", "115-1").Add("銀行金融資訊系統實務", "115-1")
            .Ext("他系a", 0.5m, "115-1", DeclaredCategory.OtherDept).Ext("他系b", 0.5m, "115-1", DeclaredCategory.OtherDept)
            .Ext("他系c", 0.5m, "115-1", DeclaredCategory.OtherDept)
            .Div("跨域學習與實踐", "通識微", 0.5m).Add("資料結構", "115-2"),
            new(0, 3, 3.0m, 0.5m, 6.5m, 121.5m, 0, 0, 1.5m, 1.5m, [ND, ND, ND, ND], [ND, ND], 0, 0));

        // 115-C 他系超過 12：4(115-1)＋4(115-1)＋4(115-2)＝12 已滿，之後的 2(115-2)、1(116-1) 都不採計（共 3 學分）；他系已修 15
        // 校外實習修習中 3（系選修的修習中）；系選修＝12；總計 12，尚缺 116；修習中 3
        yield return new("115-C 他系超過12", 115, s => s
            .Ext("他系一", 4, "115-1", DeclaredCategory.OtherDept).Ext("他系二", 4, "115-1", DeclaredCategory.OtherDept)
            .Ext("他系三", 4, "115-2", DeclaredCategory.OtherDept).Ext("他系四", 2, "115-2", DeclaredCategory.OtherDept)
            .Ext("他系五", 1, "116-1", DeclaredCategory.OtherDept)
            .Add("校外實習", "116-1", CourseStatus.InProgress),
            new(0, 0, 12, 0, 12, 116, 0, 3, 0, 12, [ND, ND, ND, ND], [ND, D], 0, 0,
                ElecNotCountedCredits: 3, OtherNote: "已修 15，最多承認 12"));

        // 115-D 重修（系選修）、尚未確認、管院共構選修：行銷管理通過兩次(115-1、115-2)→算 3，第二筆待確認 3；
        // 財務管理 3；專案管理尚未確認 3（待確認）；綠色經濟學 2 為管院共構選修（規則未確認）→ 待確認 2
        // 系選修已確認＝3＋3＝6；待確認 3＋3＋2＝8；總計 6，尚缺 122
        yield return new("115-D 系選修重修與待確認", 115, s => s
            .Add("行銷管理", "115-1").Add("行銷管理", "115-2").Add("財務管理", "115-1")
            .Add("專案管理", "115-2", CourseStatus.Unconfirmed).Add("綠色經濟學", "115-2"),
            new(0, 0, 6, 0, 6, 122, 8, 0, 6, 0, [ND, ND, ND, ND], [ND, ND], 0, 0));

        // 115-E 管院必修完成＋通識＋體育國防：管院必修 4 門×3＝12 → done；系必修 計算機概論3＋程式設計(1)4＝7；
        // 通識 6（基礎英文 A、B、英文閱讀與寫作各 2）；體育 4 筆（舊類別）＋全民國防未通過 → uncategorized.notCounted 5
        // 總計 12＋7＋6＝25，尚缺 103
        yield return new("115-E 管院必修完成＋通識體育", 115, s => s
            .Add("統計學(1)", "115-1").Add("人工智慧語言與產業應用", "115-1").Add("會計學(1)", "115-2").Add("經濟學(1)", "115-2")
            .Add("計算機概論", "115-1").Add("程式設計(1)", "115-1")
            .English(CommonStatus.Passed, "english_a", "english_b", "english_rw")
            .Ext("體育(一)", 0, "115-1", DeclaredCategory.PhysicalEd).Ext("體育(二)", 0, "115-2", DeclaredCategory.PhysicalEd)
            .Ext("體育(三)", 0, "116-1", DeclaredCategory.PhysicalEd).Ext("體育(四)", 0, "116-2", DeclaredCategory.PhysicalEd)
            .Ext("全民國防", 2, "116-1", DeclaredCategory.Military, CourseStatus.Failed),
            new(12, 7, 0, 6, 25, 103, 0, 0, 0, 0, [D, ND, ND, ND], [ND, ND], 5, 0));
    }

    [Fact]
    public void 共二十組_每個年度各五組()
    {
        var all = AllCases().ToList();
        Assert.Equal(20, all.Count);
        foreach (var y in new[] { 112, 113, 114, 115 }) Assert.Equal(5, all.Count(c => c.Year == y));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void 各類別已確認學分與判定與人工期望值一致(Case c)
    {
        var set = ImRuleSet.Load(c.Year);
        var scn = new Scn(set);
        c.Build(scn);
        var enrollments = scn.Build();
        var r = CreditProgressCalculator.Calculate(set.Rules, enrollments, scn.GeneralEd(scn.ShengengDone));
        var x = c.Expected;

        CategoryProgress Cat(string k) => r.Categories.Single(v => v.Key == k);
        Assert.Equal(x.College, Cat(Cr).Confirmed);
        Assert.Equal(x.Dept, Cat(Dr).Confirmed);
        Assert.Equal(x.Elective, Cat(De).Confirmed);
        Assert.Equal(x.Gen, Cat(Ge).Confirmed);
        Assert.Equal(x.States, new[] { Cat(Cr).State, Cat(Dr).State, Cat(De).State, Cat(Ge).State });

        Assert.Equal(128m, r.Total.Required);
        Assert.Equal(x.TotalConfirmed, r.Total.Confirmed);
        Assert.Equal(x.TotalMissing, r.Total.Missing);
        Assert.Equal(x.TotalPending, r.Total.Pending);
        Assert.Equal(x.TotalInProgress, r.Total.InProgress);

        var elective = Cat(De);
        var inDept = elective.Sub.Single(v => v.Key == CreditProgressCalculator.InDeptKey);
        var other = elective.Sub.Single(v => v.Key == CreditProgressCalculator.OtherDeptKey);
        Assert.Equal(c.Year <= 113 ? 27m : 31m, inDept.Required);
        Assert.Equal(12m, other.Required);
        Assert.Equal(x.InDept, inDept.Confirmed);
        Assert.Equal(x.Other, other.Confirmed);
        Assert.Equal(x.SubStates, new[] { inDept.State, other.State });
        Assert.Equal(x.OtherNote, other.Note);
        Assert.Equal(c.Year <= 113 ? 39m : 43m, elective.Required);
        Assert.Equal(x.ElecNotCountedCredits, elective.NotCounted.Sum(i => i.Credits));
        Assert.Equal(x.DeptNotCountedItems, Cat(Dr).NotCounted.Count);
        Assert.Equal(x.UncatNotCounted, r.Uncategorized.NotCounted.Count);
        Assert.Equal(x.UncatPending, r.Uncategorized.PendingItems.Count);

        // 不能把重疊分類重複加進總學分：總計＝四類相加；每筆已確認學分只出現在一個 counted 清單
        Assert.Equal(r.Categories.Sum(v => v.Confirmed), r.Total.Confirmed);
        var counted = r.Categories.SelectMany(v => v.Counted).ToList();
        // 通識學分來自全校共同頁的紀錄，沒有修課紀錄項目（counted 為空），所以通識已確認學分另外加
        Assert.Equal(r.Total.Confirmed, counted.Sum(i => i.Credits) + Cat(Ge).Confirmed);
        Assert.Equal(counted.Count, counted.Select(i => i.EnrollmentId).Distinct().Count());
    }

    [Fact]
    public void 四個年度規則快照的數字與科目表一致_T01()
    {
        foreach (var (year, elective, inDept, gen, genOk) in new[] { (112, 39m, 27m, 28m, true), (113, 39m, 27m, 28m, true), (114, 43m, 31m, 24m, true), (115, 43m, 31m, 24m, true) })
        {
            var r = CreditProgressCalculator.Calculate(ImRuleSet.Load(year).Rules, []);
            Assert.Equal(128m, r.Total.Required);
            var e = r.Categories.Single(c => c.Key == De);
            Assert.Equal(elective, e.Required);
            Assert.Equal(inDept, e.Sub.Single(s => s.Key == "in_dept").Required);
            Assert.Equal(12m, r.Categories.Single(c => c.Key == Cr).Required);
            Assert.Equal(49m, r.Categories.Single(c => c.Key == Dr).Required);
            var g = r.Categories.Single(c => c.Key == Ge);
            Assert.Equal(gen, g.Required);
            Assert.Equal(genOk ? S.NotDone : S.Pending, g.State); // 四個年度的通識規則都已確認；沒有任何紀錄 → 未完成
        }
    }
}
