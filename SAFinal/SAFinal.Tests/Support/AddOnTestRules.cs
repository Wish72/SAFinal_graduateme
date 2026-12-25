using SAFinal.Server.Services.Seeding;

namespace SAFinal.Tests.Support;

/// <summary>
/// 加修測試用的輔系規則（與 Data/Seed/minor-rules.json 的實際內容脫鉤，輔系規則檔更換時測試不受影響）。
/// 課名盡量使用各系科目表上的課，讓「加修學系開課單位 → 學院共構課 → 新建」三種對應都會走到；
/// 形狀與教務處輔系科目表轉錄的格式相同（見 ARCHITECTURE 2.3）。
/// </summary>
internal static class AddOnTestRules
{
    private static MinorCourseJson C(string name, decimal credits = 3) => new() { Name = name, Credits = credits };
    private static MinorRequiredJson R(string code, string name, decimal credits = 3) => new() { Code = code, Name = name, Credits = credits };

    /// <summary>資工系：必修六門（18 學分）＋選修 3 學分任選（四門供選），至少 21 學分。</summary>
    public static MinorRuleJson Csie(int year) => new()
    {
        Department = "資訊工程學系", ApplicationYear = year, MinCredits = 21, RuleConfirmed = false,
        Required = [R("R1", "計算機概論"), R("R2", "程式設計"), R("R3", "數位電路"), R("R4", "資料結構與演算法"), R("R5", "演算法設計"), R("R6", "作業系統")],
        Groups = [new() { Name = "選修課程3學分", Kind = "credits", Min = 3, Courses = [C("計算機網路"), C("系統程式"), C("計算機架構"), C("軟體工程")] }],
    };

    /// <summary>人工智慧系：必修五門，以下科目六選二（含「機器學習」），至少 21 學分；115 學年度改為六選一、至少 18 學分（用來驗證依申請學年度找規則）。</summary>
    public static MinorRuleJson Ai(int year) => new()
    {
        Department = "人工智慧學系", ApplicationYear = year, MinCredits = year >= 115 ? 18 : 21, RuleConfirmed = false,
        Required = [R("R1", "人工智慧導論"), R("R2", "機率與統計"), R("R3", "線性代數"), R("R4", "演算法"), R("R5", "資料探勘")],
        Groups = [new() { Name = year >= 115 ? "以下科目六選一" : "以下科目六選二", Kind = "courses", Min = year >= 115 ? 1 : 2,
            Courses = [C("機器學習"), C("深度學習"), C("自然語言處理"), C("電腦視覺"), C("強化學習"), C("生成式人工智慧")] }],
    };

    /// <summary>醫管系：必修「公共衛生學」可由「健康保險制度」替代。</summary>
    public static MinorRuleJson Hcm(int year) => new()
    {
        Department = "醫務管理學系", ApplicationYear = year, MinCredits = 18, RuleConfirmed = false,
        Required = [R("R1", "公共衛生學"), R("R2", "醫務管理概論"), R("R3", "醫院管理")],
        Groups = [new() { Name = "選修課程9學分", Kind = "credits", Min = 9, Courses = [C("流行病學導論"), C("醫療資訊管理"), C("研究方法"), C("專案管理")] }],
        Substitutions = [new() { RequiredCode = "R1", Name = "健康保險制度", Credits = 3, Basis = "可替代科目" }],
    };

    /// <summary>工商系：必修「會計學(1)」（管理學院的學院共構課）可由平台策略、管理數學或資訊管理替代。</summary>
    public static MinorRuleJson Ba(int year, string? pendingReason = null) => new()
    {
        Department = "工商管理學系", ApplicationYear = year, MinCredits = 12, RuleConfirmed = false, PendingReason = pendingReason,
        Required = [R("R1", "會計學(1)"), R("R2", "行銷管理")],
        Groups = [new() { Name = "選修課程6學分", Kind = "credits", Min = 6, Courses = [C("財務管理"), C("人力資源管理"), C("營運管理")] }],
        Substitutions =
        [
            new() { RequiredCode = "R1", Name = "平台策略", Credits = 3, Basis = "可替代科目" },
            new() { RequiredCode = "R1", Name = "管理數學", Credits = 3, Basis = "可替代科目" },
            new() { RequiredCode = "R1", Name = "資訊管理", Credits = 3, Basis = "可替代科目" },
        ],
    };

    /// <summary>機械系：「機械材料」只在輔系科目表上（機械系科目表的寫法是「機械材料(1)」）。</summary>
    public static MinorRuleJson Me(int year) => new()
    {
        Department = "機械工程學系", ApplicationYear = year, MinCredits = 9, RuleConfirmed = false,
        Required = [R("R1", "機械材料"), R("R2", "靜力學"), R("R3", "材料力學")],
    };

    /// <summary>數金系：只提供 113～115（112 學年度沒有）。</summary>
    public static MinorRuleJson Dfin(int year) => new()
    {
        Department = "數位金融科技學系", ApplicationYear = year, MinCredits = 9, RuleConfirmed = false,
        Required = [R("R1", "金融科技導論"), R("R2", "區塊鏈概論"), R("R3", "財務管理")],
    };

    public static List<MinorRuleJson> All() =>
    [
        Csie(114), Csie(115), Ai(113), Ai(115), Hcm(115), Ba(113, "科目表的人力資源管理等課學分寫「2 or 3」，系統未檢核"), Ba(115),
        Me(115), Dfin(113), Dfin(114), Dfin(115),
    ];
}
