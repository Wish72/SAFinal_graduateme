namespace SAFinal.Server.Services;

/// <summary>
/// 種子資料（Data/Seed/curriculum-*.json 各系規則檔）裡顯示給學生的中文文字 → 英文對照，供 <see cref="Msg.Data"/> 使用。
/// 這裡只放類別名稱、門檻名稱／標準／依據、待確認原因、單位、學分要求備註、領域與建議學期；
/// 課程名稱不放在這裡（英文課名只用選課網頁的英文名，見 Data/Seed/course-names-en.json）。
/// 新增種子文字時要同步補一筆，測試 LocalizationTests 會檢查所有 curriculum-*.json 規則檔（不含 curriculum-sources.json）的顯示文字都有對照。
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
            ["通識學分：請詳見通識中心修課規定。全人領域、英文領域、核心、多元課程25學分，其中管院共構必修「人工智慧語言與產業應用」逕為抵免多元-運算思維領域「人工智慧概論」1學分。25 學分含管院共構抵免之人工智慧概論 1 學分，扣除後為 24 學分。"] =
                $"General education credits: see the General Education Center's course requirements. 25 credits across the Whole-Person, English, Core and Diversity courses; the College of Management core required course \"{AiLanguage}\" is directly credited as 1 credit of \"{AiIntro}\" in the Diversity (Computational Thinking) domain. The 25 credits include the 1 credit of \"{AiIntro}\" credited through the College of Management core course; excluding it, the requirement is 24 credits.",
            ["通識學分：請詳見通識中心修課規定。英文領域、核心、多元課程 29 學分，人工智慧語言與產業應用抵免多元－運算思維領域人工智慧概論 1 學分後共 28 學分。"] =
                $"General education credits: see the General Education Center's course requirements. 29 credits across the English, Core and Diversity courses; after \"{AiLanguage}\" is credited as 1 credit of \"{AiIntro}\" in the Diversity (Computational Thinking) domain, the total is 28 credits.",

            // 選修領域：管院四系新增
            // 工商、數金
            ["管院共構選修"] =
                "College of Management core electives",
            // 工商
            ["數智商務領域"] =
                "Digital Intelligence Business",
            // 工商
            ["工商創業領域"] =
                "Business Entrepreneurship",
            // 工商
            ["工業管理領域"] =
                "Industrial Management",
            // 數金
            ["財務金融領域"] =
                "Finance",
            // 數金
            ["財務數量領域"] =
                "Quantitative Finance",
            // 數金
            ["財務工程領域"] =
                "Financial Engineering",
            // 數金
            ["金融科技領域"] =
                "Financial Technology",
            // 醫管
            ["系管理四選二"] =
                "Department management courses (choose two of four)",
            // 工設
            ["設計共同選修"] =
                "Design Common Electives",
            // 工設
            ["工業設計"] =
                "Industrial Design",
            // 工設
            ["醫療設計"] =
                "Medical Design",
            // 工設
            ["跨領域創新創業"] =
                "Interdisciplinary Innovation and Entrepreneurship",
            // 工設
            ["設計管理"] =
                "Design Management",
            // 工設
            ["其他"] =
                "Others",

            // 學分要求備註（原文）：管院四系新增
            // 工商
            ["企業實習課程排在三下升四上暑假進行2個月，不修企業實習課程者，需修創新創業實務講座2學分及策略管理3學分為替代科目。"] =
                "The Business Internship course is held for two months in the summer between the third and fourth years; students who do not take it must take \"Innovation and Entrepreneurship in Practice\" (2 credits) and \"Strategic Management\" (3 credits) as substitute courses.",
            // 工商
            ["系選修至少24學分，限本系(大學部)開設的課程才可認列，『平台策略』可至管院修課，其學分得列入系選修學分；另選修他系課程至多承認24學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。"] =
                "At least 24 credits of departmental electives, counted only from courses offered by this department's undergraduate program; \"Platform Strategy\" may be taken in the College of Management and its credits count toward departmental electives. Courses from other departments are recognized up to 24 credits (general education courses and elective physical education / military training courses are not counted).",
            // 工商、醫管、工設
            ["通識學分：請詳見通識中心修課規定。英文領域、核心、多元課程29學分，其中管院共構必修「人工智慧語言與產業應用」逕為抵免多元-運算思維領域「人工智慧概論」1學分後，共28學分。"] =
                "General education credits: see the General Education Center's course requirements. 29 credits across the English, Core and Diversity courses; the College of Management core required course \"AI Language and the Industrial Applications\" is directly credited as 1 credit of \"Introduction to Artificial Intelligence\" in the Diversity (Computational Thinking) domain, giving 28 credits in total.",
            // 工商
            ["系選修至少24學分，限本系(大學部)開設的課程才可認列，『平台策略』可至管院修課，其學分得列入系選修學分；另選修他系課程至多承認27學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。實習相關課程共5學分(管理專題研討1學分，企業實習4學分)。"] =
                "At least 24 credits of departmental electives, counted only from courses offered by this department's undergraduate program; \"Platform Strategy\" may be taken in the College of Management and its credits count toward departmental electives. Courses from other departments are recognized up to 27 credits (general education courses and elective physical education / military training courses are not counted). Internship-related courses total 5 credits (Seminar on Business Administration 1 credit, Business Internship 4 credits).",
            // 工商
            ["系選修至少28學分，限本系(大學部)開設的課程才可認列，『平台策略』可至管院修課，其學分得列入系選修學分；另選修他系課程至多承認27學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。實習相關課程共5學分(管理專題研討1學分，企業實習4學分)。"] =
                "At least 28 credits of departmental electives, counted only from courses offered by this department's undergraduate program; \"Platform Strategy\" may be taken in the College of Management and its credits count toward departmental electives. Courses from other departments are recognized up to 27 credits (general education courses and elective physical education / military training courses are not counted). Internship-related courses total 5 credits (Seminar on Business Administration 1 credit, Business Internship 4 credits).",
            // 工商、醫管、工設
            ["通識學分：請詳見通識中心修課規定。全人領域、英文領域、核心、多元課程25學分，其中管院共構必修「人工智慧語言與產業應用」逕為抵免多元-運算思維領域「人工智慧概論」1學分後，共24學分。"] =
                "General education credits: see the General Education Center's course requirements. 25 credits across the Whole-Person, English, Core and Diversity courses; the College of Management core required course \"AI Language and the Industrial Applications\" is directly credited as 1 credit of \"Introduction to Artificial Intelligence\" in the Diversity (Computational Thinking) domain, giving 24 credits in total.",
            // 工商
            ["系選修至少32學分，限本系(大學部)開設的課程才可認列，『平台策略』可至管院修課，其學分得列入系選修學分；另選修他系課程至多承認27學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。實習相關課程共5學分(管理專題研討1學分，企業實習4學分)。"] =
                "At least 32 credits of departmental electives, counted only from courses offered by this department's undergraduate program; \"Platform Strategy\" may be taken in the College of Management and its credits count toward departmental electives. Courses from other departments are recognized up to 27 credits (general education courses and elective physical education / military training courses are not counted). Internship-related courses total 5 credits (Seminar on Business Administration 1 credit, Business Internship 4 credits).",
            // 數金
            ["系選修至少20學分，管院共構選修課程「平台策略」得認列為系選修學分；另選修他系課程至多承認12學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。外系(所)課程與本系選修課程名稱相同者，得至外系(所)修習並認列為本系選修學分；名稱不同但課程內容相近者，經系主任審查同意得認列為本系選修學分。修讀資產管理研究所碩士班課程，其課程學分得認列為系選修學分。"] =
                "At least 20 credits of department electives are required, and the College of Management core elective \"Platform Strategy\" counts toward department electives. Courses from other departments are recognized for up to 12 credits (general education courses and elective physical education and national defense education military training courses are not included). A course offered by another department (or graduate institute) with the same name as a department elective may be taken there and counted as a department elective; a course with a different name but similar content counts if approved by the department chair after review. Credits from courses taken in the Master's program of the Graduate Institute of Asset Management count toward department electives.",
            // 數金
            ["系選修至少20學分，管院共構選修課程「平台策略」得認列為系選修學分；另選修他系課程至多承認16學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。外系(所)課程與本系選修課程名稱相同者，得至外系(所)修習並認列為本系選修學分；名稱不同但課程內容相近者，經系主任審查同意得認列為本系選修學分。修讀資產管理研究所碩士班課程，其課程學分得認列為系選修學分。"] =
                "At least 20 credits of department electives are required, and the College of Management core elective \"Platform Strategy\" counts toward department electives. Courses from other departments are recognized for up to 16 credits (general education courses and elective physical education and national defense education military training courses are not included). A course offered by another department (or graduate institute) with the same name as a department elective may be taken there and counted as a department elective; a course with a different name but similar content counts if approved by the department chair after review. Credits from courses taken in the Master's program of the Graduate Institute of Asset Management count toward department electives.",
            // 醫管
            ["系必修63學分(含校外實習必修2學分)；系訂必修課程首次修讀者不得至外系選課(重補修課程者得至外系修讀，詳見抵修清單)。"] =
                "Department required courses total 63 credits (including 2 credits of required off-campus internship). Students taking department required courses for the first time may not take them in other departments (students retaking or making up courses may take them in other departments; see the course-waiver list).",
            // 醫管
            ["系選修至少18學分(含系管理四選二課程至少6學分)；另選修他系課程至多承認7學分(通識課程至多承認4學分；體育選修及全民國防教育軍事訓練選修課程不予列入)。本系碩士班課程可認列為學士班系選修學分(課程學分一經計入學士班畢業學分數後，不得再申請抵免碩士班學分；碩士班學分抵免上限為9學分，學碩士學程生抵免學分數不在此限)。"] =
                "At least 18 credits of department electives are required (including at least 6 credits of the department's four management courses, of which two are to be chosen). Courses from other departments are recognized for up to 7 credits (general education courses are recognized for up to 4 credits; elective physical education and national defense education military training courses are not included). Courses of the department's master's program may be recognized as bachelor's program department electives (once credits are counted toward bachelor's graduation credits, they cannot later be used to apply for master's credit waivers; the cap on master's credit waivers is 9 credits, and students in the combined bachelor's-master's program are not subject to this cap).",
            // 醫管
            ["系必修55學分(含校外實習必修2學分)；系訂必修課程首次修讀者不得至外系選課(重補修課程者得至外系修讀，詳見抵修清單)。"] =
                "Department required courses total 55 credits (including 2 credits of required off-campus internship). Students taking department required courses for the first time may not take them in other departments (students retaking or making up courses may take them in other departments; see the course-waiver list).",
            // 醫管
            ["系選修至少26學分(含系管理四選二課程至少6學分)；另選修他系課程至多承認11學分(通識課程至多承認4學分；體育選修及全民國防教育軍事訓練選修課程不予列入)。本系碩士班課程可認列為學士班系選修學分(課程學分一經計入學士班畢業學分數後，不得再申請抵免碩士班學分；碩士班學分抵免上限為9學分，學碩士學程生抵免學分數不在此限)。提/延畢或其他特殊原因，經指導教授同意，可選大四上學期「畢業專題研究」5學分課程抵大四下學期「畢業專題」。"] =
                "At least 26 credits of department electives are required (including at least 6 credits of the department's four management courses, of which two are to be chosen). Courses from other departments are recognized for up to 11 credits (general education courses are recognized for up to 4 credits; elective physical education and national defense education military training courses are not included). Courses of the department's master's program may be recognized as bachelor's program department electives (once credits are counted toward bachelor's graduation credits, they cannot later be used to apply for master's credit waivers; the cap on master's credit waivers is 9 credits, and students in the combined bachelor's-master's program are not subject to this cap). For delayed graduation or other special reasons, with the advisor's consent, the 5-credit course Graduation Project Research in the fall of year 4 may substitute for Senior Project in the spring of year 4.",
            // 工設
            ["系必修58學分，含專業必修22學分、主軸必修36學分(大三主軸必修課程二選一)；服務與學習類的0學分課程不另列。三年級主軸必修課程配合特色學程，上、下學期各開設2門課，可自行選擇1門。"] =
                "Department required courses total 58 credits: 22 credits of professional required courses and 36 credits of main-track required courses (Year 3 main-track required courses are choose-one-of-two); 0-credit service and learning courses are not listed separately. The main-track required courses in Year 3 are offered together with the featured programs; two courses are offered each semester and students may choose one of them.",
            // 工設
            ["系必修63學分，含專業必修27學分、主軸必修36學分(大三主軸必修課程二選一)。三年級主軸必修課程配合特色學程，上、下學期各開設2門課，可自行選擇1門。"] =
                "Department required courses total 63 credits: 27 credits of professional required courses and 36 credits of main-track required courses (Year 3 main-track required courses are choose-one-of-two). The main-track required courses in Year 3 are offered together with the featured programs; two courses are offered each semester and students may choose one of them.",
            // 工設
            ["系選修至少21學分，選修課程得跨年級選課；另選修他系課程至多承認18學分(通識課程至多承認4學分；體育選修及全民國防教育軍事訓練選修課程不予列入)。系上規定選修科目課程，若因年級而不同或有所變動，系上可依實際狀況做課程修訂認證。暑期學程(數位內容產業)：完成至少18.5學分課程並符合系上畢業總學分修課規定，可申請提前畢業；暑假課程未列入系選修清單，系統不檢核。"] =
                "At least 21 credits of department electives are required, and elective courses may be taken across years; courses from other departments are recognized for up to 18 credits (general education courses are recognized for up to 4 credits; elective physical education and national defense education military training courses are not included). If the required elective courses of the department differ by year or change, the department may revise and certify the courses according to actual circumstances. Summer program (digital content industry): completing at least 18.5 credits of its courses and meeting the department's graduation credit requirements allows an application for early graduation; summer courses are not listed among the department electives and are not checked by the system.",
            // 工設
            ["系選修至少16學分，選修課程得跨年級選課；另選修他系課程至多承認18學分(通識課程至多承認4學分；體育選修及全民國防教育軍事訓練選修課程不予列入)。系上規定選修科目課程，若因年級而不同或有所變動，系上可依實際狀況做課程修訂認證。暑期學程(數位內容產業)：完成至少18.5學分課程並符合系上畢業總學分修課規定，可申請提前畢業；暑假課程未列入系選修清單，系統不檢核。"] =
                "At least 16 credits of department electives are required, and elective courses may be taken across years; courses from other departments are recognized for up to 18 credits (general education courses are recognized for up to 4 credits; elective physical education and national defense education military training courses are not included). If the required elective courses of the department differ by year or change, the department may revise and certify the courses according to actual circumstances. Summer program (digital content industry): completing at least 18.5 credits of its courses and meeting the department's graduation credit requirements allows an application for early graduation; summer courses are not listed among the department electives and are not checked by the system.",
            // 工設
            ["系選修至少18學分，選修課程得跨年級選課；另選修他系課程至多承認20學分(通識課程至多承認4學分；體育選修及全民國防教育軍事訓練選修課程不予列入)。系上規定選修科目課程，若因年級而不同或有所變動，系上可依實際狀況做課程修訂認證。暑期學程(數位內容產業)：完成至少18.5學分課程並符合系上畢業總學分修課規定，可申請提前畢業；暑假課程未列入系選修清單，系統不檢核。"] =
                "At least 18 credits of department electives are required, and elective courses may be taken across years; courses from other departments are recognized for up to 20 credits (general education courses are recognized for up to 4 credits; elective physical education and national defense education military training courses are not included). If the required elective courses of the department differ by year or change, the department may revise and certify the courses according to actual circumstances. Summer program (digital content industry): completing at least 18.5 credits of its courses and meeting the department's graduation credit requirements allows an application for early graduation; summer courses are not listed among the department electives and are not checked by the system.",

            // 替代依據（科目表備註）：管院四系新增
            // 工商
            ["科目表備註 8：不修企業實習者須同時修畢創新創業實務講座及策略管理"] =
                "Curriculum note 8: students who do not take the Business Internship must complete both \"Innovation and Entrepreneurship in Practice\" and \"Strategic Management\"",
            // 醫管
            ["科目表備註 6(3)：提/延畢或其他特殊原因，經指導教授同意，可選大四上學期「畢業專題研究」5學分課程抵大四下學期「畢業專題」"] =
                "Curriculum table note 6(3): for delayed graduation or other special reasons, with the advisor's consent, the 5-credit course Graduation Project Research in the fall of year 4 may substitute for Senior Project in the spring of year 4",
            // 工設
            ["科目表備註 4：三年級主軸必修課程配合特色學程，上、下學期各開設2門課，可自行選擇1門"] =
                "Curriculum table note 4: the main-track required courses in Year 3 are offered together with the featured programs; two courses are offered each semester and students may choose one of them",
            // 工設
            ["科目表備註 5：三年級主軸必修課程配合特色學程，上、下學期各開設2門課，可自行選擇1門"] =
                "Curriculum table note 5: the main-track required courses in Year 3 are offered together with the featured programs; two courses are offered each semester and students may choose one of them",

            // 建議學期（表列學年學期；一至四年級的上、下、暑見下方迴圈）：管院四系新增
            // 醫管
            ["三上、三下"] =
                "Year 3, fall and spring",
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
