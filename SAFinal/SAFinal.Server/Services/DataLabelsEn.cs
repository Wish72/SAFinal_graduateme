namespace SAFinal.Server.Services;

/// <summary>
/// 種子資料（Data/Seed/curriculum-im.json 等）裡顯示給學生的中文文字 → 英文對照，供 <see cref="Msg.Data"/> 使用。
/// 這裡只放類別名稱、門檻名稱／標準／依據、待確認原因、單位、學分要求備註、領域與建議學期；
/// 課程名稱不放在這裡（英文課名只用選課網頁的英文名，見 Data/Seed/course-names-en.json）。
/// 新增種子文字時要同步補一筆，測試 LocalizationTests 會檢查 curriculum-im.json 的文字都有對照。
/// </summary>
public static class DataLabelsEn
{
    // 備註裡提到的兩門課，英文名稱取自選課網頁（course-names-en.json），不自行翻譯
    private const string AiLanguage = "AI Language and the Industrial Applications";
    private const string AiIntro = "Introduction to Artificial Intelligence";

    public static readonly IReadOnlyDictionary<string, string> Table = Build();

    private static Dictionary<string, string> Build()
    {
        var t = new Dictionary<string, string>
        {
            // 學分類別與門檻名稱
            ["畢業總學分"] = "Total graduation credits",
            ["管院共構必修"] = "College of Management core required courses",
            ["系必修"] = "Department required courses",
            ["系選修"] = "Department electives",
            ["通識"] = "General education",
            ["學院共構必修"] = "College core required courses",
            ["深耕學園"] = "Deep Cultivation Program",
            ["英文畢業門檻"] = "English graduation requirement",
            ["體育（大一、大二必修）"] = "Physical education (required in years 1 and 2)",

            // 單位
            ["學期"] = "semesters",
            ["小時"] = "hours",

            // 門檻標準
            ["依學務處深耕學園規定"] = "As specified by the Office of Student Affairs Deep Cultivation Program",
            ["大一、大二共 4 學期體育通過（0 學分）"] = "Pass physical education in 4 semesters across years 1 and 2 (0 credits)",
            ["須達校訂英文畢業門檻標準"] = "Must meet the university's English graduation standard",

            // 門檻判定依據
            ["本年度科目表未列此項，但不能據此判定免除"] = "This year's curriculum table does not list this item, but that does not mean it is waived",
            ["科目表備註：本校訂有英文畢業門檻，請詳見語文中心規定"] = "Curriculum table note: the university sets an English graduation requirement; see the Language Center's rules",
            ["科目表備註：體育大一、大二必修 0 學分"] = "Curriculum table note: physical education is required in years 1 and 2 (0 credits)",
            ["科目表列為必修 0 學分，詳見學務處說明"] = "The curriculum table lists it as a required 0-credit item; see the Office of Student Affairs for details",

            // 待確認原因
            ["待學務處規定"] = "Pending rules from the Office of Student Affairs",
            ["待語文中心規定"] = "Pending rules from the Language Center",
            ["通識各領域學分待通識中心規定確認"] = "Credits for each general education domain are pending confirmation of the General Education Center's rules",
            ["管院共構選修是否列入本系選修，待系辦確認"] = "Whether College of Management core electives count as department electives is pending confirmation by the department office",

            // 選修領域
            ["企業管理領域"] = "Business Management",
            ["企業資訊應用領域"] = "Enterprise Information Applications",
            ["數據創新與智能互動領域"] = "Data Innovation and Intelligent Interaction",
            ["產業實務領域"] = "Industry Practice",
            ["資訊技術領域"] = "Information Technology",
            ["資訊管理領域"] = "Information Management",
            ["資通訊安全領域"] = "Information and Communications Security",

            // 學分要求備註（原文）
            ["系選修至少27學分，資管所開設之選修課程得列入本系選修學分；另選修他系課程至多承認12學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。"] =
                "At least 27 credits of department electives are required. Elective courses offered by the Graduate Institute of Information Management count toward department electives. Courses from other departments are recognized for up to 12 credits (general education courses and elective physical education and national defense education military training courses are not included).",
            ["系選修至少31學分，資管所開設之選修課程得列入本系選修學分；另選修他系課程至多承認12學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。"] =
                "At least 31 credits of department electives are required. Elective courses offered by the Graduate Institute of Information Management count toward department electives. Courses from other departments are recognized for up to 12 credits (general education courses and elective physical education and national defense education military training courses are not included).",
            ["通識學分：請詳見通識中心修課規定。全人領域、英文領域、核心、多元課程25學分，其中管院共構必修「人工智慧語言與產業應用」逕為抵免多元-運算思維領域「人工智慧概論」1學分。"] =
                $"General education credits: see the General Education Center's course requirements. 25 credits across the Whole-Person, English, Core and Diversity courses; the College of Management core required course \"{AiLanguage}\" is directly credited as 1 credit of \"{AiIntro}\" in the Diversity (Computational Thinking) domain.",
            ["通識學分：請詳見通識中心修課規定。英文領域、核心、多元課程 29 學分，人工智慧語言與產業應用抵免多元－運算思維領域人工智慧概論 1 學分後共 28 學分。"] =
                $"General education credits: see the General Education Center's course requirements. 29 credits across the English, Core and Diversity courses; after \"{AiLanguage}\" is credited as 1 credit of \"{AiIntro}\" in the Diversity (Computational Thinking) domain, the total is 28 credits.",
        };

        // 建議學期（表列學年學期）：一上、一下、二暑…
        var years = new[] { ('一', 1), ('二', 2), ('三', 3), ('四', 4) };
        foreach (var (zh, n) in years)
        {
            t[$"{zh}上"] = $"Year {n}, fall";
            t[$"{zh}下"] = $"Year {n}, spring";
            t[$"{zh}暑"] = $"Year {n}, summer";
        }
        return t;
    }
}
