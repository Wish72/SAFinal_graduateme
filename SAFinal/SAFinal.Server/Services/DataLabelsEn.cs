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
