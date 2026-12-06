# Tasks

## 1. 需求文件與 UML（MDD：先改模型）

- [x] 1.1 改寫 `SAD_W2_Student_Workbook_需求規格與流程建模_完整版.md` 的 FR-10、BR-07①～③⑥ 與 T-16 為志願序說法（後面的志願落選、拖進課表即優先排入、復原上一次操作、星期篩選）；BR-07④ 與 T-17 維持不變；在修訂紀錄加一列。驗證：全文搜尋「以新課取代」「被新課取代」只剩修訂紀錄中的歷史描述
- [x] 1.2 改寫 `UML圖/Mermaid原始檔/02-8_活動圖_預選排課.mmd`：載入志願清單 → 篩選（含星期）→ 加入／拖進課表／調整順序／移除 → 依志願序推導（衝堂或同科目？→ 標落選與原因）→ 重算學分與 25 學分線 → 提醒但不阻止 → 存本機；保留復原分支。驗證：以 `UML圖/製圖工具/render.mjs 02-8` 產生 PNG 與 SVG，打開確認文字無截斷
- [x] 1.3 改寫 `03_類別圖_領域模型.mmd` 的 `PlannedTimetable`：屬性加「志願序（有序的開課班級）」，操作改為 `resolve() 排入與落選[]`、`placeFirst(開課班級)`、`move(序號, 新序號)`、`undo()`、`totalCredits()`；關係標註 `{ordered}`；`01_使用案例圖.mmd` 的「檢查衝堂並置換」改為「依志願序檢查衝堂」；`圖稿說明.md` 的表格與第 14 點同步。驗證：重新產生 01、03 的 PNG 與 SVG，並人工核對 spec 每條需求都能在 02-8 或 03 找到對應

## 2. 推導與插入邏輯（schedule.ts）

- [x] 2.1 在 `safinal.client/src/timetable/schedule.ts` 新增 `resolvePreferences()`（design D2）與 `insertForPlacement()`（design D3），移除 `placeCourse()`、`PALETTE`、`courseColor()`。驗證：`npm run build` 通過
- [x] 2.2 新增 `safinal.client/tests/schedule.test.ts`（`node:test`）與 `package.json` 的 `test` 指令（design D9），涵蓋 spec 情境：衝堂的後面志願落選、同科目另一班、落選的課不擋後面的志願、插在最前面的衝突課之前、沒有衝突就接在最後、把落選的課拉回來、往前調後面的志願、25 學分線、落選的課不計學分、無固定時間不衝突、舊版陣列推導結果與原課表相同。驗證：`npm test` 全部通過

## 3. 志願清單與連動（TimetablePage.tsx）

- [x] 3.1 把 `planIds` 改為志願序（同一個 `localStorage` 鍵），以 `resolvePreferences()` 推導週課表、學分與落選；「加入」接在最後，開課清單卡片顯示「按加入會落選：…」或「第 N 志願・落選」；拖進週課表使用 `insertForPlacement()`，落選的課也可以拖；拖曳預覽顯示會落選的課。驗證：在瀏覽器重現 spec「衝堂取代與復原」「同科目另一班」「把落選的課拉回來」「加入前提示會落選」
- [x] 3.2 在週課表下方新增志願清單：序號、課名、教師、學分、時間、狀態與原因、上移、下移、移除；HTML5 拖拉排序並顯示插入線；25 學分線（design D4、D5）。驗證：在瀏覽器重現「往前調後面的志願」「用按鈕調整」「25 學分線」，手機寬度（375px）下用按鈕可完成排序
- [x] 3.3 所有修改志願清單的操作都顯示提示與「復原」（design D7）。驗證：在瀏覽器重現「復原調整順序」與 T-16②
- [x] 3.4 開課清單新增星期篩選（全部、一～日、無固定時間，design D8）。驗證：在瀏覽器重現「依星期篩選」
- [x] 3.5 更新 `i18n/zh-TW.ts` 與 `i18n/en.ts` 的新增與修改字串（落選原因、志願清單、25 學分線、星期篩選、提示文字、免責聲明改為「志願序只是本機草稿」）。驗證：`npm run check:i18n` 通過，英文模式下志願清單沒有殘留中文介面文字

## 4. 配色與互相標示（timetable.css）

- [x] 4.1 使用 `impeccable` skill：方塊改為中性底色加序號、必修加深、移除開課清單卡片的色條；新增 hover 互相標示（強調色只用在這裡）；落選與超過上限使用 `--danger`，低於下限改用 `--pending`，本頁不再使用 `--warn`（design D6）。驗證：在瀏覽器重現「序號對照」「互相標示」，淺色與深色主題各截圖一張，文字對比至少 4.5:1

## 5. 整合檢查

- [x] 5.1 在 `SAFinal/safinal.client` 執行 `npm test`、`npm run build`、`npm run lint`、`npm run check:i18n` 全部通過；`dotnet test SAFinal/SAFinal.Tests` 仍全部通過（後端未修改，確認沒有被影響）
- [x] 5.2 依 T-16、T-17 在瀏覽器完整走一次：把改版前存的課表放進 `localStorage` 後開啟頁面，確認「沿用舊版課表」；重新整理後志願順序與落選標示不變；用瀏覽器網路面板確認整個過程只有 `GET /api/courses`

## Workflow follow-up

- 使用者驗收後執行 `/opsx:archive`，把 delta 合併回 `openspec/specs/timetable-planner/spec.md`。
- 封存後確認 `openspec validate --specs` 通過。
