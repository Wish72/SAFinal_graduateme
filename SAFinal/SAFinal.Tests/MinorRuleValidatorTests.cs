using SAFinal.Server.Services.Seeding;
using SAFinal.Tests.Support;
using Xunit;

namespace SAFinal.Tests;

/// <summary>change add-double-major-and-minor 任務 3.2：輔系規則自洽檢查（純函式）涵蓋每條錯誤。</summary>
public class MinorRuleValidatorTests
{
    private static MinorRuleJson Valid() => AddOnTestRules.Csie(115);

    private static List<string> Errors(MinorRuleJson r) => MinorRuleValidator.Validate(r).Errors;

    [Fact]
    public void 合法規則_沒有錯誤也沒有警告()
    {
        var c = MinorRuleValidator.Validate(Valid());
        Assert.Empty(c.Errors);
        Assert.Empty(c.Warnings);
    }

    [Fact]
    public void 手寫的各份測試規則都通過檢查()
    {
        var c = MinorRuleValidator.ValidateAll(AddOnTestRules.All());
        Assert.Empty(c.Errors);
    }

    [Fact]
    public void 必修加群組達不到至少學分_錯誤()
    {
        var r = Valid();
        r.MinCredits = 31;   // 必修 18 + 選修四門全修 12 = 最多 30 學分
        Assert.Contains(Errors(r), e => e.Contains("達不到至少修習 31 學分"));
    }

    [Fact]
    public void 必修加群組最低學分超過至少學分_只警告不報錯()
    {
        var r = Valid();
        r.MinCredits = 15;
        var c = MinorRuleValidator.Validate(r);
        Assert.Empty(c.Errors);
        Assert.Contains(c.Warnings, w => w.Contains("最低學分 21") && w.Contains("至少修習 15"));
    }

    [Fact]
    public void N選M的M大於N_錯誤()
    {
        var r = AddOnTestRules.Ai(113);
        r.Groups[0].Min = 7;
        Assert.Contains(Errors(r), e => e.Contains("以下科目六選二") && e.Contains("7 門") && e.Contains("只有 6 門"));
        r.Groups[0].Min = 0;
        Assert.Contains(Errors(r), e => e.Contains("要修 0 門"));
    }

    [Fact]
    public void 學分群組的課程學分合計不足_錯誤()
    {
        var r = Valid();
        r.Groups[0].Min = 13;   // 四門共 12 學分
        Assert.Contains(Errors(r), e => e.Contains("課程學分合計 12") && e.Contains("任選 13"));
    }

    [Fact]
    public void 替代科目指向不存在的必修_錯誤()
    {
        var r = AddOnTestRules.Hcm(115);
        r.Substitutions[0].RequiredCode = "R9";
        Assert.Contains(Errors(r), e => e.Contains("健康保險制度") && e.Contains("不存在的必修"));
    }

    [Fact]
    public void 同版本課名重複_錯誤_跨必修與群組也算()
    {
        var r = Valid();
        r.Groups[0].Courses.Add(new() { Name = "作業系統", Credits = 3 });
        Assert.Contains(Errors(r), e => e.Contains("「作業系統」重複"));
    }

    [Fact]
    public void 必修編號重複或空白_錯誤()
    {
        var r = Valid();
        r.Required[1].Code = "R1";
        Assert.Contains(Errors(r), e => e.Contains("必修編號「R1」重複"));
        r = Valid();
        r.Required[0].Code = "";
        Assert.Contains(Errors(r), e => e.Contains("缺少編號"));
    }

    [Fact]
    public void 群組方式無效_錯誤()
    {
        var r = Valid();
        r.Groups[0].Kind = "任選";
        Assert.Contains(Errors(r), e => e.Contains("方式「任選」無效"));
    }

    [Fact]
    public void 基本欄位無效_錯誤()
    {
        var r = Valid();
        r.MinCredits = 0;
        r.ApplicationYear = 0;
        r.Department = " ";
        var errors = Errors(r);
        Assert.Contains(errors, e => e.Contains("缺少加修學系"));
        Assert.Contains(errors, e => e.Contains("申請學年度無效"));
        Assert.Contains(errors, e => e.Contains("必須大於 0"));
    }

    [Fact]
    public void 同一學系同學年度有兩份規則_整檔檢查報錯()
    {
        var c = MinorRuleValidator.ValidateAll([AddOnTestRules.Csie(115), AddOnTestRules.Csie(115)]);
        Assert.Contains(c.Errors, e => e.Contains("同一個學年度有 2 份規則"));
    }

    [Fact]
    public void 檔案不存在或為空陣列_載入回空清單_不丟例外()
    {
        Assert.Empty(MinorRuleJson.Load(Path.Combine(Path.GetTempPath(), "no-such-" + Guid.NewGuid().ToString("N") + ".json")));
        Assert.Empty(MinorRuleJson.Parse("[]"));
        Assert.Empty(MinorRuleJson.Parse("  "));
    }
}
