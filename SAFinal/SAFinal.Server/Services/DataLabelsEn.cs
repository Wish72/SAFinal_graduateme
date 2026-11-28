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
            ["工學院共構選修"] = "College of Engineering shared electives",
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

            // 工學院六系與人工智慧學系新增（change add-engineering-and-ai-curriculum-rules）：領域、標記、限制條件名稱、備註、待確認原因、替代依據、建議學期
            ["系必修60學分，皆為專業必修(不含體育大一、大二必修0學分)。"] =
                "60 credits of required courses, all of them professional required courses (the 0-credit Physical Education courses in Years 1 and 2 are not counted).",
            ["系選修至少38學分；另選修他系課程至多承認6學分(通識課程、體育及全民國防教育軍事訓練選修課程、重修課程及轉學(系)補修課程不予列入)。學生除必修之實驗課外，至少需選修4門以＋標示之實驗課；選修專題研究(1)及專題研究(2)得列入實驗課程1門計算。大學部學生可選修「嵌入式系統設計與實作」並用於抵修電機系學生畢業要求的選修實驗課程；課程名稱標記「*」者為大四與碩士班合開之科目。"] =
                "At least 38 credits of department electives; up to 6 credits of courses from other departments are accepted (general education courses, elective Physical Education and National Defense Education military training courses, retaken courses and transfer (department) make-up courses are not counted). Besides the required laboratory courses, students must take at least 4 elective laboratory courses marked with +; Independent Study (1) and Independent Study (2) together count as at most 1 laboratory course. Undergraduates may take Design and Implementation of Embedded Systems and use it toward the elective laboratory requirement of the Department; courses marked with * are jointly offered to seniors and master's students.",
            ["＋選修實驗課"] =
                "Elective Laboratory Courses Marked +",
            ["通識學分：請詳見通識中心修課規定。英文領域、核心、多元課程29學分。"] =
                "General education credits: see the General Education Center rules. 29 credits across the English, Core and Diversified courses.",
            ["共同選修"] =
                "Common Electives",
            ["通訊與網路"] =
                "Communications and Networking",
            ["晶片設計"] =
                "Chip Design",
            ["＋實驗課"] =
                "Laboratory Courses Marked +",
            ["實驗課（專題類）"] =
                "Project-Type Laboratory Courses",
            ["電力與控制"] =
                "Power and Control",
            ["智慧通訊與IoT系統應用技術學程"] =
                "Intelligent Communication and IoT System Application Technology Program",
            ["醫學電子"] =
                "Medical Electronics",
            ["系選修至少38學分；另選修他系課程至多承認6學分(通識課程、體育及全民國防教育軍事訓練選修課程、重修課程及轉學(系)補修課程不予列入)。學生除必修之實驗課外，至少需選修4門以＋標示之實驗課；選修專題研究(1)、專題研究(2)及「嵌入式系統設計與實作」得列入實驗課程1門計算。"] =
                "At least 38 credits of department electives; up to 6 credits of courses from other departments are accepted (general education courses, elective Physical Education and National Defense Education military training courses, retaken courses and transfer (department) make-up courses are not counted). Besides the required laboratory courses, students must take at least 4 elective laboratory courses marked with +; Independent Study (1), Independent Study (2) and Design and Implementation of Embedded Systems together count as at most 1 laboratory course.",
            ["通識學分：請詳見通識中心修課規定。全人領域、英文領域、核心、多元課程25學分。"] =
                "General education credits: see the General Education Center rules. 25 credits across the Whole-Person, English, Core and Diversified courses.",
            ["系選修至少38學分；另選修他系課程至多承認6學分(通識課程、體育及全民國防教育軍事訓練選修課程、重修課程及轉學(系)補修課程不予列入)。學生除必修之實驗課外，至少需選修4門以＋標示之實驗課；選修專題研究(1)、專題研究(2)及「嵌入式系統設計與實作」得列入實驗課程1門計算。本系碩士班開設課程可認列為學士班選修學分。"] =
                "At least 38 credits of department electives; up to 6 credits of courses from other departments are accepted (general education courses, elective Physical Education and National Defense Education military training courses, retaken courses and transfer (department) make-up courses are not counted). Besides the required laboratory courses, students must take at least 4 elective laboratory courses marked with +; Independent Study (1), Independent Study (2) and Design and Implementation of Embedded Systems together count as at most 1 laboratory course. Courses offered by the Department's master's program may be counted as bachelor's elective credits.",
            ["系必修69學分(常規學制)；體育大一、大二必修0學分、深耕學園必修0學分另依全校規定。"] =
                "69 credits of compulsory department courses (regular academic system); compulsory physical education (Years 1 and 2) and Sprout Campus carry 0 credits and follow university-wide rules.",
            ["系選修至少24學分；選修他系課程至多承認7學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)；學院共構選修課程列入他系選修。系定專業選修分高頻通訊電子、人工智慧與晶片系統、奈米材料製程、綠能照明四大領域，須包含二個專業領域(四選二)且每領域至少9學分，並應通過一門選修實驗課(科目表未逐門標示實驗課，規則檔將課名含「實驗」者與「FPGA實作」標為選修實驗課，「創意生醫感測電子實驗」得認列為一門選修實驗課)。選修電機系「計算機組織」「資料結構」可承認為電子系四大專業領域選修學分。暑期學程(電子智慧學程)學分可列為常規學期之專業領域選修學分(含選修實驗課)，規則檔已將暑期學程課程列入系選修。企業實習(1)(2)最多承認為選修學分6學分(兩門各6學分，合計12學分)。科目表分常規學制與暑期學制二擇一，本規則檔只依常規學制建置；暑期學制為必修68學分(以暑期學程課程替代「專題研究(2)」)、選修32學分(含系定專業選修至少10學分及學程選修15學分、自由學分至多7學分)，且至少含一個專業領域(四選一)，系統未建置。"] =
                "At least 24 credits of department electives; at most 7 credits of electives from other departments are admitted (general education, physical education, and military training electives are not included); college co-constructed electives are counted as electives of other departments. The department-defined major electives are divided into four fields (High-Frequency Communication Electronics, Artificial Intelligence and Chip Systems, Nanomaterials and Processing, Green Energy and Lighting); electives must include two major fields (choose two of the four) with at least 9 credits in each, and one elective laboratory course must be passed (the curriculum table does not mark laboratory courses one by one; the rules file marks courses whose names contain \"experiment/laboratory\" and \"FPGA Lab\" as elective laboratory courses, and \"Creative Biomedical Sensing Electronics and Experiments\" is admitted as one elective laboratory course). Selecting \"Computer Organization\" and \"Data Structure\" from the Department of Electrical Engineering can be admitted as elective credits within the four major fields of this department. Credits of the summer e-Wise Development Program can be listed as major-field elective credits of the regular semesters (including elective laboratory courses); the rules file lists the summer program courses as department electives. \"Industry Training\" (1) and (2) can be recognized as elective credits for at most 6 credits (the two courses are 6 credits each, 12 credits in total). The curriculum table offers a choice between the regular academic system and the summer academic system; this rules file is built only for the regular academic system. The summer academic system requires 68 compulsory credits (summer program courses replace \"Seminar (2)\") and 32 elective credits (including at least 10 credits of department-defined major electives, 15 credits of program electives, and at most 7 free credits) and at least one major field (choose one of the four); it is not built in the system.",
            ["企業實習(1)(2)最多承認為選修學分6學分，系統未檢核"] =
                "Industry Training (1) and (2) can be recognized as elective credits for at most 6 credits; not checked by the system",
            ["通識學分：請詳見通識中心修課規定，英文領域、核心、多元課程29學分。"] =
                "General education credits: please refer to the Center for General Education requirements. 29 credits of English, core, and diverse courses.",
            ["三下、四上"] =
                "Year 3 spring and Year 4 fall",
            ["電子智慧學程"] =
                "e-Wise Development Program (electronics)",
            ["人工智慧與晶片系統領域"] =
                "Artificial Intelligence and Chip Systems",
            ["奈米材料製程領域"] =
                "Nanomaterials and Processing",
            ["選修實驗課"] =
                "Elective Laboratory Courses",
            ["高頻通訊電子領域"] =
                "High-Frequency Communication Electronics",
            ["綠能照明領域"] =
                "Green Energy and Lighting",
            ["其他專業選修"] =
                "Other professional electives",
            ["機械設計領域"] =
                "Mechanical Design",
            ["精密製造領域"] =
                "Precision Manufacturing",
            ["熱流領域"] =
                "Thermal and Fluid Sciences",
            ["選修"] =
                "Electives",
            ["科目表此區塊僅標示「選修」，未寫明是否列入系定專業選修18學分，待系辦確認"] =
                "This block of the curriculum chart is labeled only \"Electives\" and does not state whether it counts toward the 18 credits of department-designated professional electives; pending confirmation by the department office.",
            ["系定專業選修至少18學分，可從機械設計、精密製造、熱流三個領域及暑期智慧製造學程中任意選修；一般選修16學分，選修他系課程均可承認學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)，至多承認16學分；學院共構選修課程列入他系選修。暑期智慧製造學程：至少須修滿15學分（含）以上，且需包含「智慧製造工程與實務」、「數據分析與實務」二門課程，通過者可抵免本系「校外實習」及「專題研究(2)」；未完成暑期學程者，其學分可視為同一領域之專業選修學分或一般選修學分；工學院所有學系開設於暑假之暑期學程課程均認列為本學程之選修科目（暑期學程課程不在本系科目表列出，系統未檢核）。"] =
                "At least 18 credits of department-designated professional electives, chosen freely from the three tracks (Mechanical Design, Precision Manufacturing, Thermal-Fluid) and the summer Smart Manufacturing program; 16 credits of general electives, for which courses from other departments are all recognized (general education courses, physical education, and national defense education military training electives are excluded), up to 16 credits; College of Engineering core electives count as other-department electives. Summer Smart Manufacturing program: at least 15 credits, including \"Smart Manufacturing Engineering and Practice\" and \"Data Analysis and Practice\"; completing it waives the department's \"Off-campus Internship\" and \"Research Project (2)\"; if the summer program is not completed, its credits may count as professional electives in the same track or as general electives; all summer courses offered by departments of the College of Engineering are recognized as electives of this program (summer program courses are not listed in the curriculum chart and are not checked by the system).",
            ["系定專業選修至少18學分，可從領域專業選修及其他專業選修中任意選修；一般選修16學分，選修他系課程均可承認學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)，至多承認16學分；學院共構選修課程列入他系選修。"] =
                "At least 18 credits of department-designated professional electives, chosen freely from the track electives and other professional electives; 16 credits of general electives, for which courses from other departments are all recognized (general education courses, physical education, and national defense education military training electives are excluded), up to 16 credits; College of Engineering core electives count as other-department electives.",
            ["系必修69學分；「工程圖學」及「圖學習作」互為搭配課程，需同時修課。"] =
                "69 credits of department required courses; \"Engineering Graphics\" and \"Graphics Practice\" are companion courses and must be taken at the same time.",
            ["系選修至少25學分，可從領域專業選修、其他專業選修及本系碩士班課程選修(「本系共同」及「學院共構」除外)；他系課程至多承認9學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)；學院共構選修課程列入他系課程。"] =
                "At least 25 credits of department electives, chosen from track professional electives, other professional electives, and the department's master's program courses (excluding \"department common\" and \"college core\" courses); other-department courses are recognized up to 9 credits (general education courses, physical education, and national defense education military training electives are excluded); College of Engineering core electives count as other-department courses.",
            ["通識學分：請詳見通識中心修課規定。AI領域課程1學分，英文領域、核心、多元課程28學分，共29學分。"] =
                "General education credits: see the General Education Center regulations. 1 credit of AI-domain courses plus 28 credits of English, core, and diverse courses, 29 credits in total.",
            ["通識學分：請詳見通識中心修課規定。全人領域、英文領域、核心、多元課程25學分，其中「人工智慧概論」1學分，全人領域、英文領域、核心、其他多元課程24學分。"] =
                "General education credits: see the General Education Center regulations. 25 credits of holistic-education, English, core, and diverse courses, including 1 credit of \"Introduction to Artificial Intelligence\" and 24 credits of holistic-education, English, core, and other diverse courses.",
            ["「軟硬體專題(3)」未通過需重修者，得以「軟硬體專題(2)」抵修該課程。"] =
                "Students who fail Software and Hardware Project (3) and must retake it may substitute Software and Hardware Project (2) for that course.",
            ["四大領域任選二"] =
                "Any two of the four fields",
            ["資訊系統設計"] =
                "Information System Design",
            ["資訊應用技術"] =
                "Information Application Technology",
            ["計算機網路技術"] =
                "Computer Network Technology",
            ["人工智慧"] =
                "Artificial Intelligence",
            ["系選修至少30學分，分為「資訊系統設計」、「資訊應用技術」、「計算機網路技術」、「人工智慧」四大領域，其中必須包含二領域選修課程，且每領域至少12學分，若一課程歸屬於多領域時，此課程僅可擇一領域計算學分；選修他系課程至多承認6學分(通識課程、體育選修及全民國防教育軍事訓練選修課程不予列入)，學院共構課程列為他系選修。以「*」標示者為資工系碩一開設之課程，大三以上學生得選修並可列入畢業學分計算。"] =
                "At least 30 credits of department electives, divided into four domains: Information System Design, Information Application Technology, Computer Network Technology and Artificial Intelligence. Courses from at least two domains are required, with at least 12 credits in each domain; a course belonging to several domains can be counted toward one domain only. Other-department courses are recognized for up to 6 credits (general education, elective physical education and elective military training courses are excluded); college-wide core courses are counted as other-department electives. Courses marked with \"*\" are offered by the department's first-year master's program; students in year 3 or above may take them and count them toward graduation credits.",
            ["系選修至少30學分，分為「資訊系統設計」、「資訊應用技術」、「計算機網路技術」、「人工智慧」四大領域，其中必須包含二領域選修課程，且每領域至少12學分，若一課程歸屬於多領域時，此課程僅可擇一領域計算學分；選修他系課程或學院共構課程最多得採認9學分，惟通識課程、體育選修課程及全民國防教育軍事訓練課程不予列入；選修人工智慧學系開設之大三(含)以上課程，得認列為本系「人工智慧」領域之選修學分，最多以12學分為限，且不列入他系課程學分數計算。以「*」標示者為資工系碩一開設之課程，大三以上學生得選修並可列入畢業學分計算。"] =
                "At least 30 credits of department electives, divided into four domains: Information System Design, Information Application Technology, Computer Network Technology and Artificial Intelligence. Courses from at least two domains are required, with at least 12 credits in each domain; a course belonging to several domains can be counted toward one domain only. Other-department courses or college-wide core courses are recognized for up to 9 credits (general education, elective physical education and military training courses are excluded). Courses at year 3 or above offered by the Department of Artificial Intelligence may be counted as electives in this department's Artificial Intelligence domain, up to 12 credits, and are not counted in the other-department credits above. Courses marked with \"*\" are offered by the department's first-year master's program; students in year 3 or above may take them and count them toward graduation credits.",
            ["系選修至少30學分，分為「資訊系統設計」、「資訊應用技術」、「計算機網路技術」、「人工智慧」四大領域，其中必須包含二領域選修課程，且每領域至少12學分，若一課程歸屬於多領域時，此課程僅可擇一領域計算學分；選修他系課程或學院共構課程最多得採認9學分，惟通識課程、體育選修課程及全民國防教育軍事訓練課程不予列入；選修人工智慧學系開設之大三(含)以上課程，得認列為本系「人工智慧」領域之選修學分，最多以12學分為限，且不列入他系課程學分數計算。「本系碩士班」選修課程可認列為學士班選修學分，並依相同領域認列；其中碩士班「人工智慧暨資訊應用」領域選修課程得擇一認列於學士班之「資訊應用技術」或「人工智慧」領域。"] =
                "At least 30 credits of department electives, divided into four domains: Information System Design, Information Application Technology, Computer Network Technology and Artificial Intelligence. Courses from at least two domains are required, with at least 12 credits in each domain; a course belonging to several domains can be counted toward one domain only. Other-department courses or college-wide core courses are recognized for up to 9 credits (general education, elective physical education and military training courses are excluded). Courses at year 3 or above offered by the Department of Artificial Intelligence may be counted as electives in this department's Artificial Intelligence domain, up to 12 credits, and are not counted in the other-department credits above. Elective courses of this department's master's program may be counted as bachelor's electives in the same domain; master's courses in the AI and Information Applications domain may be counted in either the Information Application Technology or the Artificial Intelligence domain, but not both.",
            ["核心選修"] =
                "Core Electives",
            ["材料科技"] =
                "Materials Technology",
            ["綠色製程"] =
                "Green Processes",
            ["生化科技"] =
                "Biochemical Technology",
            ["三大領域任選二"] =
                "Any two of the three fields",
            ["先進製程設計學程"] =
                "Advanced Process Design Program",
            ["科目表備註 7：未完成「先進製程設計學程」者，「工廠操作實務」可抵修「程序設計」"] =
                "Curriculum table note 7: students who do not complete the Advanced Process Design Program may take Plant Operation Practice in place of Process Design",
            ["科目表備註 6：未完成「先進製程設計學程」者，「工廠操作實務」可抵修「程序設計」"] =
                "Curriculum table note 6: students who do not complete the Advanced Process Design Program may take Plant Operation Practice in place of Process Design",
            ["通識學分：詳見通識中心修課規定。AI領域課程1學分，英文領域、核心、多元課程28學分，共29學分。"] =
                "General education credits: see the General Education Center's rules. 1 credit of AI-domain courses plus 28 credits of English, core and diversified courses, 29 credits in total.",
            ["系必修85學分；體育大一、大二必修0學分、深耕學園必修0學分，不列入。申請「先進製程設計學程」者，可選修該學程必修課程以抵免科目表灰格內之系定必修課程；未完成學程者「工廠操作實務」可抵修「程序設計」。"] =
                "Department required courses total 85 credits; physical education (years 1 and 2) and the Deep Cultivation Program are required at 0 credits and are not listed. Students who apply for the Advanced Process Design Program may take its required courses to waive the shaded department required courses in the table; students who do not complete the program may take Plant Operation Practice in place of Process Design.",
            ["系選修至少18學分，專業選修分為三大領域：「綠色製程」、「材料科技」、「生化科技」，其中「化學工程組」至少選修「綠色製程」及「生化科技」領域課程5門，其中單元操作與輸送現象(3)為必選修；「材料工程組」至少選修「材料科技」領域課程5門，其中物理冶金為必選修，系統未檢核"] =
                "Departmental electives total at least 18 credits, and professional electives fall into three domains: Green Processes, Materials Technology and Biochemical Technology. The Chemical Engineering Track must take at least 5 courses from the Green Processes and Biochemical Technology domains, with Unit Operations and Transport Phenomena (3) compulsory; the Materials Engineering Track must take at least 5 courses from the Materials Technology domain, with Physical Metallurgy compulsory. Not checked by the system",
            ["系選修至少18學分，專業選修分為三大領域：「綠色製程」、「生化科技」、「材料科技」，「化學工程組」至少選修「綠色製程」及「生化科技」領域課程5門，其中「單元操作與輸送現象(3)」為必選修；「材料工程組」至少選修「材料科技」領域課程5門，其中碩士班課程「物理冶金」為必選修，系統未檢核"] =
                "Departmental electives total at least 18 credits, and professional electives fall into three domains: Green Processes, Biochemical Technology and Materials Technology. The Chemical Engineering Track must take at least 5 courses from the Green Processes and Biochemical Technology domains, with Unit Operations and Transport Phenomena (3) compulsory; the Materials Engineering Track must take at least 5 courses from the Materials Technology domain, with the master's-level course Physical Metallurgy compulsory. Not checked by the system",
            ["系選修至少13學分，專業選修分為三大領域：「綠色製程」、「材料科技」、「生化科技」，其中至少包含前述之任二領域；另選修他系課程至多承認4學分(體育及全民國防教育軍事訓練選修課程不予列入)；學院共構選修課程列入他系選修。未完成「先進製程設計學程」者，學程課程(「工廠操作實務」除外)學分視為「綠色製程」領域專業選修學分。"] =
                "Departmental electives total at least 13 credits. Professional electives fall into three domains: Green Processes, Materials Technology and Biochemical Technology, and must include at least two of these domains. A further maximum of 4 credits of other-department courses is recognized (physical education and military training electives are excluded); College of Engineering core electives count as other-department electives. For students who do not complete the Advanced Process Design Program, the program courses (except Plant Operation Practice) count as Green Processes professional elective credits.",
            ["系選修至少18學分，專業選修分為三大領域：「綠色製程」、「生化科技」、「材料科技」，「化學工程組」與「材料工程組」另有分組選修門數條件(見待確認原因)；「學士論文」與「專題研究」不得同時修讀。本系碩士班專業選修課，大三以上學生得選修並認列為學士班學分；另選修他系課程至多承認3學分(體育及全民國防教育軍事訓練選修課程不予列入)；學院共構選修課程列入他系選修。"] =
                "Departmental electives total at least 18 credits. Professional electives fall into three domains: Green Processes, Biochemical Technology and Materials Technology; the Chemical Engineering Track and the Materials Engineering Track have additional course-count conditions (see the pending reason). Bachelor's Thesis and Research Project may not be taken at the same time. Master's-level professional electives of this department may be taken by students in year 3 or above and counted as bachelor's credits; A further maximum of 3 credits of other-department courses is recognized (physical education and military training electives are excluded); College of Engineering core electives count as other-department electives.",
            ["系選修至少13學分，專業選修分為三大領域：「綠色製程」、「材料科技」、「生化科技」，其中至少包含前述之任二領域；「學士論文」與「專題研究」不得同時修讀。另選修他系課程至多承認4學分(體育及全民國防教育軍事訓練選修課程不予列入)；學院共構選修課程列入他系選修。未完成「先進製程設計學程」者，學程課程(「工廠操作實務」除外)學分視為「綠色製程」領域專業選修學分。"] =
                "Departmental electives total at least 13 credits. Professional electives fall into three domains: Green Processes, Materials Technology and Biochemical Technology, and must include at least two of these domains. Bachelor's Thesis and Research Project may not be taken at the same time. A further maximum of 4 credits of other-department courses is recognized (physical education and military training electives are excluded); College of Engineering core electives count as other-department electives. For students who do not complete the Advanced Process Design Program, the program courses (except Plant Operation Practice) count as Green Processes professional elective credits.",
            ["系選修至少18學分，專業選修分為三大領域：「綠色製程」、「材料科技」、「生化科技」，「化學工程組」與「材料工程組」另有分組選修門數條件(見待確認原因)；「學士論文」與「專題研究」不得同時修讀。另選修他系課程至多承認3學分(體育及全民國防教育軍事訓練選修課程不予列入)；學院共構選修課程列入他系選修。未完成「先進製程設計學程」者，學程課程(「工廠操作實務」除外)學分視為「綠色製程」領域專業選修學分。"] =
                "Departmental electives total at least 18 credits. Professional electives fall into three domains: Green Processes, Materials Technology and Biochemical Technology; the Chemical Engineering Track and the Materials Engineering Track have additional course-count conditions (see the pending reason). Bachelor's Thesis and Research Project may not be taken at the same time. A further maximum of 3 credits of other-department courses is recognized (physical education and military training electives are excluded); College of Engineering core electives count as other-department electives. For students who do not complete the Advanced Process Design Program, the program courses (except Plant Operation Practice) count as Green Processes professional elective credits.",
            ["系必修82學分，含「化學工程組」與「材料工程組」的分組必修各13學分(科目表小計只計其中一組)；規則檔以化學工程組課程列為必修，材料工程組對應課程列為待確認的替代。體育大一、大二必修0學分，不列入。申請「先進製程設計學程」者，可選修該學程必修課程以抵免科目表灰格內之系定必修課程；未完成學程者「工廠操作實務」可抵修「程序設計」。"] =
                "Department required courses total 82 credits, including 13 credits of track-specific required courses for each of the Chemical Engineering Track and the Materials Engineering Track (the table subtotal counts only one track); the rule file lists the Chemical Engineering Track courses as required and the corresponding Materials Engineering Track courses as substitutes pending confirmation. Physical education (years 1 and 2) is required at 0 credits and is not listed. Students who apply for the Advanced Process Design Program may take its required courses to waive the shaded department required courses in the table; students who do not complete the program may take Plant Operation Practice in place of Process Design.",
            ["科目表分組必修：「化學工程組」修「有機化學(2)」，「材料工程組」修「電子材料」，依所屬組別擇一，系統無法判斷學生分組，列為待確認"] =
                "Curriculum table track requirement: the Chemical Engineering Track takes Organic Chemistry(Ⅱ) and the Materials Engineering Track takes Electronic Materials; choose according to your track; the system cannot determine the student's track, so this is pending confirmation.",
            ["科目表分組必修：「化學工程組」修「熱力學」，「材料工程組」修「材料熱力學」，依所屬組別擇一，系統無法判斷學生分組，列為待確認"] =
                "Curriculum table track requirement: the Chemical Engineering Track takes Thermodynamics and the Materials Engineering Track takes Materials Thermodynamics; choose according to your track; the system cannot determine the student's track, so this is pending confirmation.",
            ["科目表分組必修：「化學工程組」修「程序控制」，「材料工程組」修「結晶學與繞射概論」，依所屬組別擇一，系統無法判斷學生分組，列為待確認"] =
                "Curriculum table track requirement: the Chemical Engineering Track takes Process Control and the Materials Engineering Track takes Introduction to Crystallography and Diffraction; choose according to your track; the system cannot determine the student's track, so this is pending confirmation.",
            ["科目表分組必修：「化學工程組」修「單元操作與輸送現象(2)」，「材料工程組」修「計算材料科學」，依所屬組別擇一，系統無法判斷學生分組，列為待確認"] =
                "Curriculum table track requirement: the Chemical Engineering Track takes Unit Operations and Transport Phenomena(Ⅱ) and the Materials Engineering Track takes Computational Materials Science; choose according to your track; the system cannot determine the student's track, so this is pending confirmation.",
            ["科目表分組必修：「化學工程組」修「化學工程實驗(2)」，「材料工程組」修「材料工程實驗(2)」，依所屬組別擇一，系統無法判斷學生分組，列為待確認"] =
                "Curriculum table track requirement: the Chemical Engineering Track takes Chemical Engineering Laboratory(Ⅱ) and the Materials Engineering Track takes Materials Engineering Laboratory(Ⅱ); choose according to your track; the system cannot determine the student's track, so this is pending confirmation.",
            ["系必修82學分，含「化學工程組」與「材料工程組」的分組必修各13學分(科目表小計只計其中一組)；規則檔以化學工程組課程列為必修，材料工程組對應課程列為待確認的替代。體育大一、大二必修0學分，不列入。"] =
                "Department required courses total 82 credits, including 13 credits of track-specific required courses for each of the Chemical Engineering Track and the Materials Engineering Track (the table subtotal counts only one track); the rule file lists the Chemical Engineering Track courses as required and the corresponding Materials Engineering Track courses as substitutes pending confirmation. Physical education (years 1 and 2) is required at 0 credits and is not listed.",
            ["系必修含分組必修 13 學分，化學工程組修「有機化學(2)」「熱力學」「程序控制」「單元操作與輸送現象(2)」「化學工程實驗(2)」，材料工程組修「電子材料」「材料熱力學」「結晶學與繞射概論」「計算材料科學」「材料工程實驗(2)」，依學生分組而定，系統未檢核"] =
                "Department required courses include 13 credits of track-specific courses: the Chemical Engineering track takes \"Organic Chemistry (2)\", \"Thermodynamics\", \"Process Control\", \"Unit Operations and Transport Phenomena (2)\" and \"Chemical Engineering Laboratory (2)\"; the Materials Engineering track takes \"Electronic Materials\", \"Materials Thermodynamics\", \"Introduction to Crystallography and Diffraction\", \"Computational Materials Science\" and \"Materials Engineering Laboratory (2)\". This depends on the student's track and is not checked by the system.",
            ["再生創新醫材"] =
                "Regenerative and Innovative Biomaterials",
            ["精準數位診斷"] =
                "Precision Digital Diagnostics",
            ["醫療機電與力學"] =
                "Medical Mechatronics and Mechanics",
            ["生醫材料與感測"] =
                "Biomaterials and Bio-sensing",
            ["生醫資訊與影像"] =
                "Biomedical Informatics and Imaging",
            ["專業領域擇一"] =
                "One professional field",
            ["必選三選一"] =
                "Choose one of three required options",
            ["系必修59學分。"] =
                "Department required courses total 59 credits.",
            ["系必修61學分。"] =
                "Department required courses total 61 credits.",
            ["系必修65學分(含實務研究6學分)；實務研究須包含「學士論文」「企業實習」「海外研習」三選一(「海外研習」包含雙聯學位計畫)，並於大三下學期結束前繳交「實務研究申請表」，其中選擇「學士論文」者，於預計完成學士論文之學期再選修。"] =
                "Department required courses total 65 credits (including 6 credits of Practical Research). Practical Research must be one of Bachelor's Thesis, Industrial Practical Training or Overseas Study (Overseas Study includes dual-degree programs); the Practical Research application form must be submitted before the end of the spring semester of year 3, and students who choose Bachelor's Thesis enroll in it in the semester in which they expect to complete the thesis.",
            ["系選修須含二個專業領域選修課程至少23學分(多領域課程僅可擇一領域計算學分)，原文未寫明是兩個領域合計或各自至少23學分，無法寫成自動檢核條件，系統未檢核"] =
                "Department electives must include at least 23 credits of elective courses from two professional areas (a course belonging to several areas can be counted toward only one area); the original text does not say whether the 23 credits are combined across the two areas or required in each, so it cannot be written as an automatic check; not checked by the system",
            ["選修40學分，含必選三選一(「海外研習」包含雙聯學位計畫；其中選擇「學士論文」者，於預計完成學士論文之學期再選修)；系選修至少30學分(本系三大核心專業領域「醫療機電與力學」「生醫材料與感測」「生醫資訊與影像」，其中必須包含二個領域選修課程至少23學分，若一課程歸屬於多領域時，此課程僅可擇一領域計算學分)；至多承認外系10學分(通識課程、體育選修及全民國防教育軍事訓練選修課程不予列入)；學院共構選修課程列入外系選修。以「*」標示者為醫工系碩士班開設之該門課程，學士班學生得選修並可列入畢業學分計算。"] =
                "40 credits of electives, including one course chosen from three required options (Overseas Study includes dual-degree programs; students who choose Bachelor's Thesis enroll in it in the semester in which they expect to complete the thesis); at least 30 credits of department electives (the three core professional areas \"Medical Mechatronics and Mechanics\", \"Biomaterials and Bio-sensing\" and \"Biomedical Informatics and Imaging\", which must include at least 23 credits of elective courses from two of the areas; a course that belongs to several areas can be counted toward only one area); courses from other departments are recognized for up to 10 credits (general education courses, elective physical education and national defense education military training courses are not included); college co-constructed elective courses are counted as electives of other departments. Courses marked with \"*\" are offered by the Master's program of the Department of Biomedical Engineering; bachelor's students may take them and count their credits toward graduation.",
            ["選修40學分，系選修至少30學分(本系三大核心專業領域「醫療機電與力學」「生醫材料與感測」「生醫資訊與影像」，其中必須包含二個領域選修課程至少23學分，若一課程歸屬於多領域時，此課程僅可擇一領域計算學分)；至多承認外系10學分(通識課程、體育選修及全民國防教育軍事訓練選修課程不予列入)；學院共構選修課程列入外系選修。以「*」標示者為醫工系碩士班開設之該門課程，學士班學生得選修並可列入畢業學分計算。"] =
                "40 credits of electives; at least 30 credits of department electives (the three core professional areas \"Medical Mechatronics and Mechanics\", \"Biomaterials and Bio-sensing\" and \"Biomedical Informatics and Imaging\", which must include at least 23 credits of elective courses from two of the areas; a course that belongs to several areas can be counted toward only one area); courses from other departments are recognized for up to 10 credits (general education courses, elective physical education and national defense education military training courses are not included); college co-constructed elective courses are counted as electives of other departments. Courses marked with \"*\" are offered by the Master's program of the Department of Biomedical Engineering; bachelor's students may take them and count their credits toward graduation.",
            ["選修42學分，含必選三選一(「海外研習」包含雙聯學位計畫；其中選擇「學士論文」者，於預計完成學士論文之學期再選修)；系選修至少30學分(本系三大核心專業領域「醫療機電與力學」「生醫材料與感測」「生醫資訊與影像」，其中必須包含二個領域選修課程至少23學分，若一課程歸屬於多領域時，此課程僅可擇一領域計算學分)；至多承認外系12學分(通識課程、體育選修及全民國防教育軍事訓練選修課程不予列入)；學院共構選修課程列入外系選修。以「*」標示者為醫工系碩士班開設之該門課程，學士班學生得選修並可列入畢業學分計算。"] =
                "42 credits of electives, including one course chosen from three required options (Overseas Study includes dual-degree programs; students who choose Bachelor's Thesis enroll in it in the semester in which they expect to complete the thesis); at least 30 credits of department electives (the three core professional areas \"Medical Mechatronics and Mechanics\", \"Biomaterials and Bio-sensing\" and \"Biomedical Informatics and Imaging\", which must include at least 23 credits of elective courses from two of the areas; a course that belongs to several areas can be counted toward only one area); courses from other departments are recognized for up to 12 credits (general education courses, elective physical education and national defense education military training courses are not included); college co-constructed elective courses are counted as electives of other departments. Courses marked with \"*\" are offered by the Master's program of the Department of Biomedical Engineering; bachelor's students may take them and count their credits toward graduation.",
            ["選修42學分，含必選三選一(「海外研習」包含雙聯學位計畫；其中選擇「學士論文」者，於預計完成學士論文之學期再選修)；系選修至少30學分(本系二大核心專業領域「再生創新醫材」與「精準數位診斷」，其中單一專業領域選修課程至少21學分，若一課程歸屬於多領域時，此課程僅可擇一領域計算學分)；至多承認外系12學分(通識課程、體育選修及全民國防教育軍事訓練選修課程不予列入)；學院共構選修課程列入外系選修。本系碩士班開設之專業領域選修課程，本系學士班大三、大四學生得選修並可列入該領域畢業學分計算。"] =
                "42 credits of electives, including one course chosen from three required options (Overseas Study includes dual-degree programs; students who choose Bachelor's Thesis enroll in it in the semester in which they expect to complete the thesis); at least 30 credits of department electives (the two core professional areas \"Regenerative and Innovative Biomaterials\" and \"Precision Digital Diagnostics\", of which at least 21 credits must come from a single professional area; a course that belongs to several areas can be counted toward only one area); courses from other departments are recognized for up to 12 credits (general education courses, elective physical education and national defense education military training courses are not included); college co-constructed elective courses are counted as electives of other departments. Courses in professional-area electives offered by the department's master's program may be taken by bachelor's students in years 3 and 4 and counted toward graduation credits of that area.",
            ["選修三選一"] =
                "Choose one of three electives",
            ["系選修40學分，必須至少修本系開設選修課程達30學分（他系課程承認上限科目表未明寫，依選修40學分減本系30學分計為10學分）；本系碩士班選修課程皆可認列為系選修學分（標示虛線欄位請選讀本系碩士班開設課程，標示✽請選讀大學部113學年度入學三年級開設課程）。"] =
                "Department electives total 40 credits and at least 30 credits must be taken from courses offered by this department (the cap on other-department courses is not stated in the curriculum table; it is calculated as 10 credits, i.e. 40 elective credits minus 30 in-department credits); Master's program electives of this department are all recognized as department elective credits (courses in dashed cells should be taken from this department's master's program, and courses marked ✽ should be taken from the 3rd-year courses of the College of Intelligent Computing for students admitted in 113).",
            ["通識學分：請詳見通識中心修課規定。英文領域、核心、多元課程29學分，其中必修「AI程式語言」逕為抵免多元-運算思維領域「人工智慧概論」1學分後，共28學分。"] =
                "General education credits: please refer to the General Education Center's rules. English, core and diverse courses total 29 credits, of which the required course \"Programming Language for AI\" is directly credited toward \"Introduction to Artificial Intelligence\" (1 credit) in the Diverse - Computational Thinking domain, leaving 28 credits.",
            ["系選修40學分，必須至少修本系開設選修課程達30學分（他系課程承認上限科目表未明寫，依選修40學分減本系30學分計為10學分）；本系碩士班選修課程皆可認列為系選修學分（標示虛線欄位請選讀本系碩士班開設課程）。"] =
                "Department electives total 40 credits and at least 30 credits must be taken from courses offered by this department (the cap on other-department courses is not stated in the curriculum table; it is calculated as 10 credits, i.e. 40 elective credits minus 30 in-department credits); Master's program electives of this department are all recognized as department elective credits (courses in dashed cells should be taken from this department's master's program).",
            ["系選修至少33學分，必須修本系開設選修課程；另選修他系課程至多承認10學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。選修資訊工程學系開設之大三（含）以上課程，得認列為本系選修學分，最多以12學分為限，且不列入他系課程學分數計算。本系碩士班選修課程皆可認列為系選修學分（標示虛線欄位請選讀本系碩士班開設課程）。採認健康數據科學研究所「基因組數據科學」課程學分。"] =
                "At least 33 credits of department electives must be taken from courses offered by this department; other-department elective courses are recognized up to 10 credits (general education courses, physical education and military training elective courses are not counted). Courses at the 3rd-year level or above offered by the Department of Computer Science and Information Engineering may be recognized as department electives, up to 12 credits, and are not counted toward the other-department credit cap. Master's program electives of this department are all recognized as department elective credits (courses in dashed cells should be taken from this department's master's program). Credits of \"Genome Data Science\" offered by the Graduate Institute of Health Data Science are recognized.",
            ["通識學分：請詳見通識中心修課規定。全人領域、英文領域、核心、多元課程25學分，其中必修「AI程式語言」逕為抵免多元-運算思維領域「人工智慧概論」1學分後，共24學分。"] =
                "General education credits: please refer to the General Education Center's rules. Holistic education, English, core and diverse courses total 25 credits, of which the required course \"Programming Language for AI\" is directly credited toward \"Introduction to Artificial Intelligence\" (1 credit) in the Diverse - Computational Thinking domain, leaving 24 credits.",
            ["系選修至少33學分，必須修本系開設選修課程；另選修他系課程至多承認10學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。「普通物理學」、「有機化學」及「普通生物學」為選修三選一，且須修習通過。選修資訊工程學系開設之大三（含）以上課程，得認列為本系選修學分，最多以12學分為限，且不列入他系課程學分數計算。本系碩士班選修課程皆可認列為系選修學分（標示虛線欄位請選讀本系碩士班開設課程）。"] =
                "At least 33 credits of department electives must be taken from courses offered by this department; other-department elective courses are recognized up to 10 credits (general education courses, physical education and military training elective courses are not counted). \"General Physics\", \"Organic Chemistry\" and \"General Biology\" are a choose-one-of-three elective group, and the chosen course must be passed. Courses at the 3rd-year level or above offered by the Department of Computer Science and Information Engineering may be recognized as department electives, up to 12 credits, and are not counted toward the other-department credit cap. Master's program electives of this department are all recognized as department elective credits (courses in dashed cells should be taken from this department's master's program).",
            ["四大專業領域任選二"] =
                "Choose two of the four professional fields",
            ["科目表寫畢業學分最低 133 學分，但必修 60、選修 44、通識 25 合計為 129；114 版相同的各類學分寫的是 129，疑為筆誤，待系辦確認"] =
                "The course table states a minimum of 133 graduation credits, but required (60), elective (44) and general education (25) credits add up to 129; the AY 114 table with the same figures states 129, so this appears to be a typo pending confirmation by the department office",

            // 醫學院十個系／學制新增（change add-medical-college-curriculum-rules）
            ["五"] =
                "Year 5",
            ["五上"] =
                "Year 5 Fall",
            ["五下"] =
                "Year 5 Spring",
            ["六"] =
                "Year 6",
            ["六下"] =
                "Year 6 Spring",
            ["一～六年級"] =
                "Years 1 to 6",
            ["六年級實習選修(16學分)"] =
                "Year 6 Clerkship Electives (16 credits)",
            ["選修課程(備註)"] =
                "Elective Courses Listed in the Notes",
            ["醫學人文核心基礎課程"] =
                "Core Foundational Medical Humanities Courses",
            ["醫學人文系選修"] =
                "Medical Humanities Departmental Electives",
            ["醫學人文選修課程(一)"] =
                "Medical Humanities Electives (I)",
            ["醫學人文選修課程(二)"] =
                "Medical Humanities Electives (II)",
            ["醫學人文選修課程(一)至少一門"] =
                "At least one Medical Humanities Elective (I) course",
            ["醫學人文選修課程(二)至少一門"] =
                "At least one Medical Humanities Elective (II) course",
            ["通識學分：請詳見通識中心修課規定。AI領域課程1學分、英文領域、核心、多元課程28學分，共29學分。"] =
                "General education credits: please refer to the General Education Center regulations. 1 credit of AI-domain courses plus 28 credits of English-domain, core and diverse courses, 29 credits in total.",
            ["表列必修178學分(含校內實習必修4學分、校外實習必修66學分)，其中六年級「以下選修16學分」的16學分改列為系選修，故系必修為162學分。必須修滿醫學人文核心基礎課程(打＊者)共9學分，始能修習大四「醫療人文與臨床倫理」必修課程；必須達成大一至大三所有醫學人文課程的修課要求，始能修習該課程。"] =
                "Listed required credits: 178 (including 4 credits of on-campus clerkship and 66 credits of off-campus clerkship). The 16 credits of \"select 16 credits from the following\" in Year 6 are counted as departmental electives here, so departmental required credits are 162. Students must complete 9 credits of core foundational medical humanities courses (marked with an asterisk) before taking the fourth-year required course \"Medical Humanities and Clinical Ethics\", and must meet all medical humanities course requirements of Years 1 to 3 before taking that course.",
            ["表列選修17學分：系選修至少13學分(指定之醫學人文系選修課程至少13學分，醫學人文選修課程(一)與(二)兩群組各至少選修一門)，另選修他系課程至多承認4學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。另加六年級「以下選修16學分」(自所列實習課程選修16學分，表列計入必修)，故本系至少13＋16＝29學分、他系至多4學分，合計33學分。「選修課如下」所列課程列為系選修，是否可計入未另有規定。"] =
                "Listed elective credits: 17. At least 13 credits of departmental electives (at least 13 credits from designated medical humanities elective courses, with at least one course from each of the two groups, Medical Humanities Electives (I) and (II)); up to 4 credits of courses from other departments are recognized (general education, physical education and national defense military training electives are not counted). In addition, the 16 credits of \"select 16 credits from the following\" in Year 6 (counted as required in the table), so at least 13 + 16 = 29 in-department credits and up to 4 other-department credits, 33 credits in total. Courses under \"elective courses are as follows\" are listed as departmental electives; whether they count is not otherwise specified.",
            ["表列必修179學分(含校內實習必修4學分、校外實習必修66學分)，其中六年級「以下選修16學分」的16學分改列為系選修，故系必修為163學分。必須修滿醫學人文核心基礎課程(打＊者)共9學分，始能修習大四「醫療人文與臨床倫理」必修課程；必須達成大一至大三所有醫學人文課程的修課要求，始能修習該課程。"] =
                "Listed required credits: 179 (including 4 credits of on-campus clerkship and 66 credits of off-campus clerkship). The 16 credits of \"select 16 credits from the following\" in Year 6 are counted as departmental electives here, so departmental required credits are 163. Students must complete 9 credits of core foundational medical humanities courses (marked with an asterisk) before taking the fourth-year required course \"Medical Humanities and Clinical Ethics\", and must meet all medical humanities course requirements of Years 1 to 3 before taking that course.",
            ["七"] =
                "Year 7 (clinical clerkship)",
            ["二寒"] =
                "Year 2, winter break",
            ["三寒"] =
                "Year 3, winter break",
            ["四寒"] =
                "Year 4, winter break",
            ["六年級臨床實習選修"] =
                "Year 6 clinical clerkship electives",
            ["畢業學分：300學分(必修265學分含中醫實習45學分、西醫實習52學分；選修6學分；通識29學分)。"] =
                "Total graduation credits: 300 credits (265 credits required, including 45 credits of Chinese medicine clerkship and 52 credits of Western medicine clerkship; 6 credits of electives; 29 credits of general education).",
            ["科目表必修265學分，含六年級臨床實習「以下選修4學分」；該4學分本檔改列系選修，系必修列為261學分。必修含中醫實習45學分與西醫實習；必修成績不及格需重修者，校內外暑修須專案呈報，經課程負責人及校方同意始予採計。"] =
                "The course table lists 265 required credits, including the Year 6 clinical clerkship group labeled \"elective, 4 credits below\"; those 4 credits are moved to department electives in this file, so department required courses are 261 credits. Required courses include 45 credits of Chinese medicine clerkship and the Western medicine clerkship. Students who must retake a failed required course in a summer session on or off campus need to submit a special proposal, and the credits count only with the approval of the course director and the university.",
            ["選修他系課程至多承認 4 學分，其中必須於醫學系開設之醫學人文選修課程(一)(二)中至少修一門 2 學分，該兩門為他系課程，系統未檢核"] =
                "At most 4 credits of courses from other departments are recognized, and at least one 2-credit course must be taken from the Medical Humanities electives (I) or (II) offered by the Department of Medicine; these are other-department courses, so the system does not check this",
            ["科目表選修6學分：系選修至少2學分；選修他系課程至多承認4學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)，其中必須於醫學系所開設「醫學人文選修課程(一)、(二)」中至少修習一門2學分課程。另六年級臨床實習「以下選修4學分」計於科目表必修小計，本檔併入系選修，須自該區課程選滿4學分，故本系下限為2+4=6學分，系選修合計10學分。"] =
                "The table requires 6 elective credits: at least 2 credits of department electives, and other-department courses recognized for at most 4 credits (general education courses and elective physical education and national defense education military training courses are not included), which must include at least one 2-credit course from the Medical Humanities electives (I) and (II) offered by the Department of Medicine. The Year 6 clinical clerkship group labeled \"elective, 4 credits below\" is counted in the table's required subtotal; this file moves it into department electives, so 4 credits must be completed from that group. The in-department minimum is therefore 2 + 4 = 6 credits and department electives total 10 credits.",
            ["通識學分：請詳見通識中心修課規定。AI領域課程1學分，英文領域、核心、多元課程28學分，合計29學分。"] =
                "General education credits: see the General Education Center requirements. 1 credit of AI domain courses and 28 credits of English, core and diverse courses, 29 credits in total.",
            ["畢業學分：300學分(必修265學分含中醫實習45學分、西醫實習51學分；選修6學分；通識29學分)。"] =
                "Total graduation credits: 300 credits (265 credits required, including 45 credits of Chinese medicine clerkship and 51 credits of Western medicine clerkship; 6 credits of electives; 29 credits of general education).",
            ["通識學分：請詳見通識中心修課規定。AI領域課程「人工智慧概論」1學分為醫學系與中醫系特定科目，若未修習通過僅能補修醫學系或中醫系開設之「人工智慧概論」；英文領域、核心、多元課程28學分，合計29學分。"] =
                "General education credits: see the General Education Center requirements. The 1-credit AI domain course \"Introduction to Artificial Intelligence\" is a designated course of the Department of Medicine and the Department of Chinese Medicine; if it has not been passed, it can only be made up by taking the course offered by either department. 28 credits of English, core and diverse courses, 29 credits in total.",
            ["中醫系單主修畢業學分：301學分(必修266學分含中醫實習45學分、西醫實習52學分；選修6學分；通識29學分)。"] =
                "Total graduation credits for the Chinese Medicine single-major program: 301 credits (266 credits required, including 45 credits of Chinese medicine clerkship and 52 credits of Western medicine clerkship; 6 credits of electives; 29 credits of general education).",
            ["科目表必修266學分，含六年級臨床實習「以下選修4學分」；該4學分本檔改列系選修，系必修列為262學分。必修含中醫實習45學分與西醫實習；必修成績不及格需重修者，校內外暑修須專案呈報，經課程負責人及校方同意始予採計。"] =
                "The course table lists 266 required credits, including the Year 6 clinical clerkship group labeled \"elective, 4 credits below\"; those 4 credits are moved to department electives in this file, so department required courses are 262 credits. Required courses include 45 credits of Chinese medicine clerkship and the Western medicine clerkship. Students who must retake a failed required course in a summer session on or off campus need to submit a special proposal, and the credits count only with the approval of the course director and the university.",
            ["中醫系單主修畢業學分：301學分(必修266學分含中醫實習45學分、西醫實習36學分；選修6學分；通識29學分)。"] =
                "Total graduation credits for the Chinese Medicine single-major program: 301 credits (266 credits required, including 45 credits of Chinese medicine clerkship and 36 credits of Western medicine clerkship; 6 credits of electives; 29 credits of general education).",
            ["中醫系單主修畢業學分：297學分(必修266學分含中醫實習45學分、西醫實習36學分；選修6學分；通識25學分)。"] =
                "Total graduation credits for the Chinese Medicine single-major program: 297 credits (266 credits required, including 45 credits of Chinese medicine clerkship and 36 credits of Western medicine clerkship; 6 credits of electives; 25 credits of general education).",
            ["中醫系單主修畢業學分：297.5學分(必修266.5學分含中醫實習45學分、西醫實習36學分；選修6學分；通識25學分)。"] =
                "Total graduation credits for the Chinese Medicine single-major program: 297.5 credits (266.5 credits required, including 45 credits of Chinese medicine clerkship and 36 credits of Western medicine clerkship; 6 credits of electives; 25 credits of general education).",
            ["科目表必修266.5學分，含六年級臨床實習「以下選修4學分」；該4學分本檔改列系選修，系必修列為262.5學分。必修含中醫實習45學分與西醫實習；必修成績不及格需重修者，校內外暑修須專案呈報，經課程負責人及校方同意始予採計。"] =
                "The course table lists 266.5 required credits, including the Year 6 clinical clerkship group labeled \"elective, 4 credits below\"; those 4 credits are moved to department electives in this file, so department required courses are 262.5 credits. Required courses include 45 credits of Chinese medicine clerkship and the Western medicine clerkship. Students who must retake a failed required course in a summer session on or off campus need to submit a special proposal, and the credits count only with the approval of the course director and the university.",
            ["中醫系雙主修畢業學分：317學分(必修282學分含中醫實習45學分、西醫實習63學分；選修6學分；通識29學分)。"] =
                "Total graduation credits for the Chinese Medicine double-major program: 317 credits (282 credits required, including 45 credits of Chinese medicine clerkship and 63 credits of Western medicine clerkship; 6 credits of electives; 29 credits of general education).",
            ["科目表必修282學分(含中醫實習45學分、西醫實習63學分)，含六年級臨床實習「以下選修16學分」；該16學分本檔改列系選修，系必修列為266學分。必修成績不及格需重修者，校內外暑修須專案呈報，經課程負責人及校方同意始予採計。"] =
                "The course table lists 282 required credits (including 45 credits of Chinese medicine clerkship and 63 credits of Western medicine clerkship), including the Year 6 clinical clerkship group labeled \"elective, 16 credits below\"; those 16 credits are moved to department electives in this file, so department required courses are 266 credits. Students who must retake a failed required course in a summer session on or off campus need to submit a special proposal, and the credits count only with the approval of the course director and the university.",
            ["科目表選修6學分：系選修至少2學分；選修他系課程至多承認4學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)，其中必須於醫學系所開設「醫學人文選修課程(一)、(二)」中至少修習一門2學分課程。另六年級臨床實習「以下選修16學分」計於科目表必修小計，本檔併入系選修，須自該區課程選滿16學分，故本系下限為2+16=18學分，系選修合計22學分。"] =
                "The table requires 6 elective credits: at least 2 credits of department electives, and other-department courses recognized for at most 4 credits (general education courses and elective physical education and national defense education military training courses are not included), which must include at least one 2-credit course from the Medical Humanities electives (I) and (II) offered by the Department of Medicine. The Year 6 clinical clerkship group labeled \"elective, 16 credits below\" is counted in the table's required subtotal; this file moves it into department electives, so 16 credits must be completed from that group. The in-department minimum is therefore 2 + 16 = 18 credits and department electives total 22 credits.",
            ["通識學分：請詳見通識中心修課規定。AI領域課程1學分；英文領域、核心、多元課程28學分。"] =
                "General education credits: see the General Education Center requirements. 1 credit of AI domain courses and 28 credits of English, core and diverse courses.",
            ["中醫系雙主修畢業學分：317學分(必修282學分含中醫實習45學分、西醫實習64學分；選修6學分；通識29學分)。"] =
                "Total graduation credits for the Chinese Medicine double-major program: 317 credits (282 credits required, including 45 credits of Chinese medicine clerkship and 64 credits of Western medicine clerkship; 6 credits of electives; 29 credits of general education).",
            ["科目表必修282學分(含中醫實習45學分、西醫實習64學分)，含六年級臨床實習「以下選修16學分」；該16學分本檔改列系選修，系必修列為266學分。必修成績不及格需重修者，校內外暑修須專案呈報，經課程負責人及校方同意始予採計。"] =
                "The course table lists 282 required credits (including 45 credits of Chinese medicine clerkship and 64 credits of Western medicine clerkship), including the Year 6 clinical clerkship group labeled \"elective, 16 credits below\"; those 16 credits are moved to department electives in this file, so department required courses are 266 credits. Students who must retake a failed required course in a summer session on or off campus need to submit a special proposal, and the credits count only with the approval of the course director and the university.",
            ["通識學分：請詳見通識中心修課規定。AI領域課程「人工智慧概論」1學分課程為醫學系與中醫系特定科目，若未修習通過僅能補修醫學系或中醫系開設之「人工智慧概論」；英文領域、核心、多元課程28學分。"] =
                "General education credits: see the General Education Center requirements. The 1-credit AI domain course \"Introduction to Artificial Intelligence\" is a designated course of the Department of Medicine and the Department of Chinese Medicine; if it has not been passed, it can only be made up by taking the course offered by either department. 28 credits of English, core and diverse courses.",
            ["中醫系雙主修畢業學分：318學分(必修283學分含中醫實習45學分、西醫實習64學分；選修6學分；通識29學分)。"] =
                "Total graduation credits for the Chinese Medicine double-major program: 318 credits (283 credits required, including 45 credits of Chinese medicine clerkship and 64 credits of Western medicine clerkship; 6 credits of electives; 29 credits of general education).",
            ["科目表必修283學分(含中醫實習45學分、西醫實習64學分)，含六年級臨床實習「以下選修16學分」；該16學分本檔改列系選修，系必修列為267學分。必修成績不及格需重修者，校內外暑修須專案呈報，經課程負責人及校方同意始予採計。修習「醫學研究與論文寫作(1)」0.5學分可抵認「醫學研究與論文寫作(1)」0學分；修習「醫學研究與論文寫作(1)」0.5學分和「醫學研究與論文寫作(2)」0.5學分可抵認「醫學研究與論文寫作(2)」1學分。"] =
                "The course table lists 283 required credits (including 45 credits of Chinese medicine clerkship and 64 credits of Western medicine clerkship), including the Year 6 clinical clerkship group labeled \"elective, 16 credits below\"; those 16 credits are moved to department electives in this file, so department required courses are 267 credits. Students who must retake a failed required course in a summer session on or off campus need to submit a special proposal, and the credits count only with the approval of the course director and the university. Taking \"Medical Research and Thesis Writing (1)\" for 0.5 credit may be recognized as \"Medical Research and Thesis Writing (1)\" for 0 credits; taking \"Medical Research and Thesis Writing (1)\" (0.5 credit) together with \"Medical Research and Thesis Writing (2)\" (0.5 credit) may be recognized as \"Medical Research and Thesis Writing (2)\" for 1 credit.",
            ["中醫系雙主修畢業學分：318學分(必修283學分含中醫實習45學分、西醫實習48學分；選修6學分；通識29學分)。"] =
                "Total graduation credits for the Chinese Medicine double-major program: 318 credits (283 credits required, including 45 credits of Chinese medicine clerkship and 48 credits of Western medicine clerkship; 6 credits of electives; 29 credits of general education).",
            ["科目表必修283學分(含中醫實習45學分、西醫實習48學分)，含六年級臨床實習「以下選修16學分」；該16學分本檔改列系選修，系必修列為267學分。必修成績不及格需重修者，校內外暑修須專案呈報，經課程負責人及校方同意始予採計。修習「醫學研究與論文寫作(1)」0.5學分可抵認「醫學研究與論文寫作(1)」0學分；修習「醫學研究與論文寫作(1)」0.5學分和「醫學研究與論文寫作(2)」0.5學分可抵認「醫學研究與論文寫作(2)」1學分。"] =
                "The course table lists 283 required credits (including 45 credits of Chinese medicine clerkship and 48 credits of Western medicine clerkship), including the Year 6 clinical clerkship group labeled \"elective, 16 credits below\"; those 16 credits are moved to department electives in this file, so department required courses are 267 credits. Students who must retake a failed required course in a summer session on or off campus need to submit a special proposal, and the credits count only with the approval of the course director and the university. Taking \"Medical Research and Thesis Writing (1)\" for 0.5 credit may be recognized as \"Medical Research and Thesis Writing (1)\" for 0 credits; taking \"Medical Research and Thesis Writing (1)\" (0.5 credit) together with \"Medical Research and Thesis Writing (2)\" (0.5 credit) may be recognized as \"Medical Research and Thesis Writing (2)\" for 1 credit.",
            ["中醫系雙主修畢業學分：314學分(必修283學分含中醫實習45學分、西醫實習48學分；選修6學分；通識25學分)。"] =
                "Total graduation credits for the Chinese Medicine double-major program: 314 credits (283 credits required, including 45 credits of Chinese medicine clerkship and 48 credits of Western medicine clerkship; 6 credits of electives; 25 credits of general education).",
            ["科目表必修283學分(含中醫實習45學分、西醫實習48學分)，含六年級臨床實習「以下選修16學分」；該16學分本檔改列系選修，系必修列為267學分。必修成績不及格需重修者，校內外暑修須專案呈報，經課程負責人及校方同意始予採計。"] =
                "The course table lists 283 required credits (including 45 credits of Chinese medicine clerkship and 48 credits of Western medicine clerkship), including the Year 6 clinical clerkship group labeled \"elective, 16 credits below\"; those 16 credits are moved to department electives in this file, so department required courses are 267 credits. Students who must retake a failed required course in a summer session on or off campus need to submit a special proposal, and the credits count only with the approval of the course director and the university.",
            ["系必修84學分(含校外實習必修26學分)。"] =
                "Department required courses total 84 credits (including 26 credits of required off-campus internship).",
            ["選修16學分：系選修至少12學分；選修他系課程至多承認4學分(體育及全民國防教育軍事訓練選修課程不予列入)。系選修請參閱每學期公佈之「長庚大學護理學系推薦選修課程一覽表」。護理學系碩士班選修課程「人工智慧於健康照護的應用」、「人工智慧在健康照護研究的應用」、「安寧照護」、「人類性學」及「進階臨床藥學」開放三、四年級同學選修，可認列為學士班系選修學分。"] =
                "Electives total 16 credits: at least 12 credits of department electives; courses from other departments are recognized for up to 4 credits (physical education and military training electives are not counted). For department electives, see the Department of Nursing recommended elective course list published each semester. Master's elective courses \"Artificial Intelligence in Healthcare Applications\", \"Artificial Intelligence in Healthcare Research Applications\", \"Hospice Care\", \"Human Sexuality\" and \"Advanced Clinical Pharmacy\" are open to year 3 and 4 students and may be counted as bachelor's department elective credits.",
            ["系選修課程依每學期公布之推薦選修課程一覽表，系統未收錄，系統未檢核"] =
                "Department electives follow the recommended elective course list published each semester, which the system does not include; not checked by the system",
            ["選修20學分：系選修至少16學分；選修他系課程至多承認4學分(體育及全民國防教育軍事訓練選修課程不予列入)。系選修請參閱每學期公佈之「長庚大學護理學系推薦選修課程一覽表」。護理學系碩士班選修課程「人工智慧於健康照護的應用」、「人工智慧在健康照護研究的應用」、「安寧照護」、「人類性學」及「進階臨床藥學」開放三、四年級同學選修，可認列為學士班系選修學分。"] =
                "Electives total 20 credits: at least 16 credits of department electives; courses from other departments are recognized for up to 4 credits (physical education and military training electives are not counted). For department electives, see the Department of Nursing recommended elective course list published each semester. Master's elective courses \"Artificial Intelligence in Healthcare Applications\", \"Artificial Intelligence in Healthcare Research Applications\", \"Hospice Care\", \"Human Sexuality\" and \"Advanced Clinical Pharmacy\" are open to year 3 and 4 students and may be counted as bachelor's department elective credits.",
            ["系必修83學分(含校外實習必修26學分)。"] =
                "Department required courses total 83 credits (including 26 credits of required off-campus internship).",
            ["選修5學分：系選修至少1學分；選修他系課程至多承認4學分(體育及全民國防教育軍事訓練選修課程不予列入)。系選修請參閱每學期公佈之「長庚大學護理學系推薦選修課程一覽表」。一年級「普通生物學」學士後護理學系未開課，可至醫學院相關科系選修；選修生醫系之「普通生物學-基礎班」必須修畢上、下學期各2學分(共4學分)，才可抵修本系之「普通生物學」2學分。"] =
                "Electives total 5 credits: at least 1 credit of department electives; courses from other departments are recognized for up to 4 credits (physical education and military training electives are not counted). For department electives, see the Department of Nursing recommended elective course list published each semester. General Biology is not offered by the post-baccalaureate nursing program in year 1; students may take it in related departments of the College of Medicine, and must complete both semesters (2 credits each, 4 credits in total) of Basic General Biology offered by the Department of Biomedical Sciences to be credited for the 2-credit General Biology.",
            ["選修5學分：系選修至少1學分；選修他系課程至多承認4學分(體育及全民國防教育軍事訓練選修課程不予列入)。系選修請參閱每學期公佈之「長庚大學護理學系推薦選修課程一覽表」。一年級「普通生物學」學士後護理學系未開課，可至醫學院相關科系選修；選修生醫系之「普通生物學-基礎班」必須修畢上、下學期各2學分(共4學分)，才可抵修本系之「普通生物學」2學分。護理學系碩士班選修課程「人工智慧於健康照護的應用」、「人工智慧在健康照護研究的應用」、「安寧照護」、「人類性學」及「進階臨床藥學」開放二、三年級同學選修，可認列為學士後系選修學分。"] =
                "Electives total 5 credits: at least 1 credit of department electives; courses from other departments are recognized for up to 4 credits (physical education and military training electives are not counted). For department electives, see the Department of Nursing recommended elective course list published each semester. General Biology is not offered by the post-baccalaureate nursing program in year 1; students may take it in related departments of the College of Medicine, and must complete both semesters (2 credits each, 4 credits in total) of Basic General Biology offered by the Department of Biomedical Sciences to be credited for the 2-credit General Biology. Master's elective courses \"Artificial Intelligence in Healthcare Applications\", \"Artificial Intelligence in Healthcare Research Applications\", \"Hospice Care\", \"Human Sexuality\" and \"Advanced Clinical Pharmacy\" are open to year 2 and 3 students and may be counted as post-baccalaureate department elective credits.",
            ["碩士班選修課程"] =
                "Master's elective courses",
            ["四上、四下"] =
                "Year 4, fall and spring",
            ["一上、一下"] =
                "Year 1, fall and spring",
            ["二上、二下"] =
                "Year 2, fall and spring",
            ["二至三上"] =
                "Years 2 to 3, fall",
            ["二下、三上"] =
                "Year 2 spring and Year 3 fall",
            ["畢業前須完成一個專業學程（基因遺傳與分子檢驗專業學程、人工輔助生殖技術專業學程、細胞與病理檢驗專業學程、醫用生物科技專業學程之一），系統未檢核"] =
                "Before graduation, students must complete one professional program (one of: Gene Genetics and Molecular Diagnostics Professional Program, Assisted Reproductive Technology Professional Program, Cell and Pathology Examination Professional Program, Medical Biotechnology Professional Program); not checked by the system",
            ["畢業前須完成一個專業學程（基因遺傳與分子檢驗專業學程、人工輔助生殖技術專業學程、細胞與病理檢驗專業學程、醫用生物科技專業學程、精準與人工智慧醫檢專業學程、再生醫學與人工輔助生殖技術專業學程、國際移動力增能微學程之一），系統未檢核"] =
                "Before graduation, students must complete one professional program (one of: Gene Genetics and Molecular Diagnostics Professional Program, Assisted Reproductive Technology Professional Program, Cell and Pathology Examination Professional Program, Medical Biotechnology Professional Program, Precision and AI Medical Laboratory Professional Program, Regenerative Medicine and Assisted Reproductive Technology Professional Program, International Mobility Enhancement Micro-program); not checked by the system",
            ["畢業前須完成一個系內學程（精準與人工智慧醫檢專業學程、再生醫學與人工輔助生殖技術專業學程、國際移動力增能微學程之一），系統未檢核"] =
                "Before graduation, students must complete one department program (one of: Precision and AI Medical Laboratory Professional Program, Regenerative Medicine and Assisted Reproductive Technology Professional Program, International Mobility Enhancement Micro-program); not checked by the system",
            ["系必修94學分(含校外實習必修21學分)。"] =
                "Department required courses total 94 credits (including 21 credits of required off-campus internship).",
            ["系必修93學分(含校外實習必修21學分)。"] =
                "Department required courses total 93 credits (including 21 credits of required off-campus internship).",
            ["選修7學分，其中系選修至少3學分；選修他系課程至多承認4學分(體育及全民國防教育軍事訓練選修課程不予列入)。"] =
                "Electives total 7 credits, including at least 3 credits of department electives; courses from other departments are accepted for at most 4 credits (physical education and national defense military training electives are not counted).",
            ["選修12學分，其中系選修至少8學分；選修他系課程至多承認4學分(體育及全民國防教育軍事訓練選修課程不予列入)。"] =
                "Electives total 12 credits, including at least 8 credits of department electives; courses from other departments are accepted for at most 4 credits (physical education and national defense military training electives are not counted).",
            ["系必修97學分(含校外實習必修18學分)。"] =
                "Department required courses total 97 credits (including 18 credits of required off-campus internship).",
            ["系必修98學分(含校外實習必修18學分)。"] =
                "Department required courses total 98 credits (including 18 credits of required off-campus internship).",
            ["選修6學分，其中系選修至少2學分(除上表所列專業選修科目外，細胞生物學(醫技系)、生物化學(護理系)、分子生物學(醫技系)、藥理學概論(生醫系)亦承認為本系專業選修)；選修他系課程至多承認4學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。"] =
                "Electives total 6 credits, including at least 2 credits of department electives (besides the professional electives listed in the table, Cell Biology (Medical Biotechnology), Biochemistry (Nursing), Molecular Biology (Medical Biotechnology) and Basic Pharmacology (Biomedical Sciences) are also accepted as this department's professional electives); courses from other departments are accepted for at most 4 credits (general education, physical education and national defense military training electives are not counted).",
            ["他系課程（列為系選修）"] =
                "Courses from other departments (counted as department electives)",
            ["系必修98學分(含校外實習必修24學分)。"] =
                "Department required courses total 98 credits (including 24 credits of required off-campus clinical practicum).",
            ["系必修99學分(含校外實習必修24學分)。"] =
                "Department required courses total 99 credits (including 24 credits of required off-campus clinical practicum).",
            ["選修16學分：系選修至少12學分；另選修他系課程至多承認4學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。"] =
                "16 elective credits: at least 12 credits of department electives; courses from other departments are recognized for up to 4 credits (general education courses and elective Physical Education and National Defense Education military training courses are not counted).",
            ["四"] =
                "Year 4",
            ["其他選修"] =
                "Other electives",
            ["永續創新學院課程（列為系選修）"] =
                "College of Sustainable Innovation courses (counted as department electives)",
            ["系必修101學分(含校外臨床實習必修30學分)。"] =
                "Department required courses total 101 credits (including 30 credits of required off-campus clinical practicum).",
            ["選修10學分：系選修至少5學分；另選修他系課程至多承認5學分(通識課程、體育選修及全民國防教育軍事訓練選修課程不予列入)。表上標示「永續創新學院」之課程列於專業選修。"] =
                "10 elective credits: at least 5 credits of department electives; courses from other departments are recognized for up to 5 credits (general education courses and elective Physical Education and National Defense Education military training courses are not counted). Courses marked College of Sustainable Innovation are listed under professional electives.",
            ["選修12學分：系選修至少7學分；另選修他系課程至多承認5學分(通識課程、體育選修及全民國防教育軍事訓練選修課程不予列入)。本系行為科學碩士班職能治療學組開設課程可認列為系選修學分(表上以「行科碩班開設」標示者已列入選修)；永續創新學院開設課程列於選修。"] =
                "12 elective credits: at least 7 credits of department electives; courses from other departments are recognized for up to 5 credits (general education courses and elective Physical Education and National Defense Education military training courses are not counted). Courses of the department's Master of Science in Behavioral Sciences, Occupational Therapy track, may be recognized as department electives (those marked as offered by the master's program are already listed among the electives); courses offered by the College of Sustainable Innovation are listed among the electives.",
            ["選修12學分：系選修至少7學分；另選修他系課程至多承認5學分(通識課程、體育選修及全民國防教育軍事訓練選修課程不予列入)。本系行為科學碩士班職能治療學組開設課程可認列為系選修學分；高齡友善智慧宜居環境設計(IH1019)等6門永續創新學院開設課程可認列為本系系選修學分。"] =
                "12 elective credits: at least 7 credits of department electives; courses from other departments are recognized for up to 5 credits (general education courses and elective Physical Education and National Defense Education military training courses are not counted). Courses of the department's Master of Science in Behavioral Sciences, Occupational Therapy track, may be recognized as department electives; 6 courses offered by the College of Sustainable Innovation, including Smart Applications for Health Promotion and Livable Communities (IH1019), may be recognized as department electives.",
            ["必修88學分(含臨床實習18學分)。"] =
                "Required courses total 88 credits (including 18 credits of clinical practicum).",
            ["系選修至少9學分；另選修他系課程至多承認4學分(體育及全民國防教育軍事訓練選修課程不予列入)。生物化學為系選修科目，列入畢業學分，至多承認4學分，可至醫學院相關系所選修(科目表該列未標示學分，故未列入系選修課程清單)。臨床醫學研究所呼吸暨重症照護組開設之「分子生物學」、「基本生物醫學實驗技術」、「心肺運動醫學」、「實證健康照護」可認列為系選修學分。體育為三、四年級選修，軍訓為二、三年級選修，選修之體育及軍訓不列入畢業總學分計算。"] =
                "At least 9 credits of department electives; in addition, courses from other departments are recognized for at most 4 credits (physical education and national defense education military training electives are not included). Biochemistry is a department elective that counts toward graduation credits, recognized for at most 4 credits, and may be taken in related departments of the College of Medicine (the credit column of this row is blank in the table, so it is not listed among the elective courses). Courses in the Graduate Institute of Clinical Medicine, Respiratory Care and Critical Care group, namely \"Molecular Biology\", \"Basic Biomedical Laboratory Techniques\", \"Cardiopulmonary Exercise Medicine\", and \"Evidence-Based Health Care\", may be counted as department elective credits. Physical education is an elective in the third and fourth years and military training is an elective in the second and third years; elective physical education and military training credits are not counted toward total graduation credits.",
            ["系選修至少13學分；另選修他系課程至多承認4學分(體育及全民國防教育軍事訓練選修課程不予列入)。生物化學為系選修科目，列入畢業學分，至多承認4學分，可至醫學院相關系所選修(科目表該列未標示學分，故未列入系選修課程清單)。臨床醫學研究所呼吸暨重症照護組開設之「分子生物學」、「基本生物醫學實驗技術」、「心肺運動醫學」、「實證健康照護」可認列為系選修學分。體育為三、四年級選修，軍訓為二、三年級選修，選修之體育及軍訓不列入畢業總學分計算。"] =
                "At least 13 credits of department electives; in addition, courses from other departments are recognized for at most 4 credits (physical education and national defense education military training electives are not included). Biochemistry is a department elective that counts toward graduation credits, recognized for at most 4 credits, and may be taken in related departments of the College of Medicine (the credit column of this row is blank in the table, so it is not listed among the elective courses). Courses in the Graduate Institute of Clinical Medicine, Respiratory Care and Critical Care group, namely \"Molecular Biology\", \"Basic Biomedical Laboratory Techniques\", \"Cardiopulmonary Exercise Medicine\", and \"Evidence-Based Health Care\", may be counted as department elective credits. Physical education is an elective in the third and fourth years and military training is an elective in the second and third years; elective physical education and military training credits are not counted toward total graduation credits.",
            ["系選修至少13學分；另選修他系課程至多承認4學分(體育及全民國防教育軍事訓練選修課程不予列入)。生物化學為系選修科目，列入畢業學分，至多承認4學分，可至醫學院相關系所選修(科目表該列未標示學分，故未列入系選修課程清單)。臨研所呼吸暨重症照護組碩士班課程可認列為本系學士班系選修學分。體育為三、四年級選修，軍訓為二、三年級選修，選修之體育及軍訓不列入畢業總學分計算。"] =
                "At least 13 credits of department electives; in addition, courses from other departments are recognized for at most 4 credits (physical education and national defense education military training electives are not included). Biochemistry is a department elective that counts toward graduation credits, recognized for at most 4 credits, and may be taken in related departments of the College of Medicine (the credit column of this row is blank in the table, so it is not listed among the elective courses). Master's courses of the Respiratory Care and Critical Care group, Graduate Institute of Clinical Medicine, may be counted as department elective credits of this bachelor's program. Physical education is an elective in the third and fourth years and military training is an elective in the second and third years; elective physical education and military training credits are not counted toward total graduation credits.",
            ["全英生資專業學程"] =
                "English-Taught Bioinformatics Professional Program",
            ["外系學生雙主修本系，得免除須完成本系至少一個畢業學程之條件；本系學生至外系雙主修，如完成外系雙主修要求，亦可免除須完成本系至少一個畢業學程之條件。"] =
                "Students from other departments who double-major in this department are exempt from the requirement to complete at least one graduation program of this department; students of this department who double-major in another department are likewise exempt if they complete that department's double-major requirements.",
            ["必修56學分。"] =
                "Required courses total 56 credits.",
            ["必修57學分。"] =
                "Required courses total 57 credits.",
            ["生技產業專業學程"] =
                "Biotechnology Industry Professional Program",
            ["生醫研究專業學程"] =
                "Biomedical Research Professional Program",
            ["畢業前須至少完成下列學程之一：生醫研究專業學程、生技產業專業學程、臨床試驗專業學程、全英生物資訊專業學程、基礎臨床試驗學程(暑期制)，系統未檢核"] =
                "Before graduation, students must complete at least one of the following programs: the Biomedical Research Professional Program, the Biotechnology Industry Professional Program, the Clinical Trial Professional Program, and the English-Taught Bioinformatics Professional Program, and the Basic Clinical Trial Program (summer format); not checked by the system",
            ["畢業前須至少完成下列學程之一：生醫研究專業學程、生技產業專業學程、臨床試驗專業學程、全英生物資訊專業學程，系統未檢核"] =
                "Before graduation, students must complete at least one of the following programs: the Biomedical Research Professional Program, the Biotechnology Industry Professional Program, the Clinical Trial Professional Program, and the English-Taught Bioinformatics Professional Program; not checked by the system",
            ["系選修至少41學分；另選修他系課程至多承認4學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。列於校級跨領域學程及生醫系專業學程之外系課程，完成學程者，其學分數可納入系選修學分。本系學生修習以下碩士班課程，可認列為本系系選修：生物醫學研究所(先進蛋白質生物標誌偵測與定量技術、先進蛋白質生物標誌偵測與定量技術實作、果蠅模型應用於人類疾病研究特論、生物資料庫管理及應用、模式動物:蜜蜂、老化研究特論、人類分子遺傳學)；生物科技產業碩士學程(生技智慧財產權、生物製藥檢測、生物製藥檢測實作、三創(創新、創意、創業)課程)；人工智慧系碩士班(生物資訊分析、臨床資訊工程)。"] =
                "At least 41 credits of department electives; in addition, courses from other departments are recognized for at most 4 credits (general education courses, physical education, and national defense education military training electives are not included). Courses from other departments that are listed in a university-level interdisciplinary program or in a professional program of this department count toward department electives for students who complete that program. The following master's courses taken by students of this department may be counted as department electives: Graduate Institute of Biomedical Sciences (Protein biomarker detection and quantification by advanced technologies, Practical course of protein biomarker detection and quantification by advanced technologies, Drosophila Model and Human Diseases, Biobank management and application, An animal model: honey bees, Special Topics in Aging Research, Human Molecular Genetics); Master's Program in Biotechnology Industry (Intellectual Properties in Biomedical Industry, Biopharmaceutical Testing, Biopharmaceutical Testing Operations, Innovation, creativity and entrepreneurship course); Master's Program of the Department of Artificial Intelligence (Bioinformatics Analysis, Clinical informatics).",
            ["系選修至少42學分；另選修他系課程至多承認4學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。列於校級跨領域學程及生醫系專業學程之外系課程，完成學程者，其學分數可納入系選修學分。本系學生修習以下碩士班課程，可認列為本系系選修：生物醫學研究所(先進蛋白質生物標誌偵測與定量技術、先進蛋白質生物標誌偵測與定量技術實作、果蠅模型應用於人類疾病研究特論、生物資料庫管理及應用、模式動物:蜜蜂、老化研究特論、人類分子遺傳學)；生物科技產業碩士學程(生技智慧財產權、生物製藥檢測、生物製藥檢測實作、三創(創新、創意、創業)課程)；人工智慧系碩士班(生物資訊分析、臨床資訊工程)。"] =
                "At least 42 credits of department electives; in addition, courses from other departments are recognized for at most 4 credits (general education courses, physical education, and national defense education military training electives are not included). Courses from other departments that are listed in a university-level interdisciplinary program or in a professional program of this department count toward department electives for students who complete that program. The following master's courses taken by students of this department may be counted as department electives: Graduate Institute of Biomedical Sciences (Protein biomarker detection and quantification by advanced technologies, Practical course of protein biomarker detection and quantification by advanced technologies, Drosophila Model and Human Diseases, Biobank management and application, An animal model: honey bees, Special Topics in Aging Research, Human Molecular Genetics); Master's Program in Biotechnology Industry (Intellectual Properties in Biomedical Industry, Biopharmaceutical Testing, Biopharmaceutical Testing Operations, Innovation, creativity and entrepreneurship course); Master's Program of the Department of Artificial Intelligence (Bioinformatics Analysis, Clinical informatics).",
            ["系選修至少43學分；另選修他系課程至多承認4學分(通識課程、體育及全民國防教育軍事訓練選修課程不予列入)。列於校級跨領域學程及生醫系專業學程之外系課程，完成學程者，其學分數可納入系選修學分。本系學生修習以下碩士班課程，可認列為本系系選修：生物醫學研究所(先進蛋白質生物標誌偵測與定量技術、先進蛋白質生物標誌偵測與定量技術實作、果蠅模型應用於人類疾病研究特論、生物資料庫管理及應用、模式動物:蜜蜂、老化研究特論、人類分子遺傳學)；生物科技產業碩士學程(生技智慧財產權、生物製藥檢測、生物製藥檢測實作、三創(創新、創意、創業)課程)；人工智慧系碩士班(生物資訊分析、臨床資訊工程)。"] =
                "At least 43 credits of department electives; in addition, courses from other departments are recognized for at most 4 credits (general education courses, physical education, and national defense education military training electives are not included). Courses from other departments that are listed in a university-level interdisciplinary program or in a professional program of this department count toward department electives for students who complete that program. The following master's courses taken by students of this department may be counted as department electives: Graduate Institute of Biomedical Sciences (Protein biomarker detection and quantification by advanced technologies, Practical course of protein biomarker detection and quantification by advanced technologies, Drosophila Model and Human Diseases, Biobank management and application, An animal model: honey bees, Special Topics in Aging Research, Human Molecular Genetics); Master's Program in Biotechnology Industry (Intellectual Properties in Biomedical Industry, Biopharmaceutical Testing, Biopharmaceutical Testing Operations, Innovation, creativity and entrepreneurship course); Master's Program of the Department of Artificial Intelligence (Bioinformatics Analysis, Clinical informatics).",
            ["臨床試驗專業學程"] =
                "Clinical Trial Professional Program",
            ["通識學分：請詳見通識中心修課規定。英文領域、核心、多元課程 29 學分，其中 AI 領域課程 1 學分、英文領域、核心、多元課程 28 學分。"] =
                "General education credits: see the General Education Center's regulations. 29 credits across English, core, and diverse courses, including 1 credit of AI-domain courses and 28 credits of English, core, and diverse courses.",
            ["科目表寫畢業學分 143 學分，但必修 98、選修 16、通識 25 合計為 139；112、113 版通識為 29 時合計 143，疑為 114 版未同步更新，待系辦確認"] =
                "The course table states 143 graduation credits, but required (98), elective (16) and general education (25) credits add up to 139; with 29 general education credits as in the AY 112 and 113 tables the total would be 143, so the AY 114 table appears not to have been updated, pending confirmation by the department office",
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
