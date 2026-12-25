"""期末簡報產生器：15 分鐘（含 demo），使用 UML圖/簡報版 的精簡圖。

用法：python 簡報/製作工具/build_deck.py
產出：簡報/期末簡報_畢業學分與門檻檢視系統.pptx（講稿與時間配置在每頁的備忘稿）
"""
from pathlib import Path

from PIL import Image
from pptx import Presentation
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE
from pptx.enum.text import MSO_ANCHOR, PP_ALIGN
from pptx.oxml.ns import qn
from pptx.util import Inches, Pt

ROOT = Path(__file__).resolve().parents[2]
FIG = ROOT / "UML圖" / "簡報版" / "PNG"
OUT = ROOT / "簡報" / "期末簡報_畢業學分與門檻檢視系統.pptx"
FONT = "Microsoft JhengHei"

NAVY = RGBColor(0x1F, 0x3A, 0x5A)
INK = RGBColor(0x22, 0x2B, 0x36)
MUTED = RGBColor(0x5B, 0x6B, 0x7D)
ACCENT = RGBColor(0xE3, 0x98, 0x00)
TINT = RGBColor(0xEE, 0xF3, 0xF9)
LINE = RGBColor(0xC9, 0xD6, 0xE5)
WHITE = RGBColor(0xFF, 0xFF, 0xFF)
GREEN = RGBColor(0x2E, 0x7D, 0x4F)
BLUE = RGBColor(0x2F, 0x6B, 0xA8)
GRAY = RGBColor(0x7A, 0x84, 0x90)

prs = Presentation()
prs.slide_width, prs.slide_height = Inches(13.333), Inches(7.5)
BLANK = prs.slide_layouts[6]
SW = 13.333
page = 0


# ---------- 基本工具 ----------
def _font(run, size, color, bold):
    f = run.font
    f.name = FONT
    f.size = Pt(size)
    f.bold = bold
    f.color.rgb = color
    rpr = run._r.get_or_add_rPr()
    for tag in ("a:latin", "a:ea", "a:cs"):
        el = rpr.find(qn(tag))
        if el is None:
            el = rpr.makeelement(qn(tag), {})
            rpr.append(el)
        el.set("typeface", FONT)


def text(slide, x, y, w, h, paras, size=16, color=INK, bold=False, align=PP_ALIGN.LEFT,
         anchor=MSO_ANCHOR.TOP, space=6, margin=0.05, line=1.15):
    """paras：字串或 [(文字, {size,color,bold})...] 的清單；字串中 **粗體** 會加粗。"""
    tb = slide.shapes.add_textbox(Inches(x), Inches(y), Inches(w), Inches(h))
    tf = tb.text_frame
    tf.word_wrap = True
    tf.vertical_anchor = anchor
    for side in ("margin_left", "margin_right", "margin_top", "margin_bottom"):
        setattr(tf, side, Inches(margin))
    if isinstance(paras, str):
        paras = [paras]
    for i, p in enumerate(paras):
        para = tf.paragraphs[0] if i == 0 else tf.add_paragraph()
        para.alignment = align
        para.space_after = Pt(space)
        para.line_spacing = line
        runs = p if isinstance(p, list) else [
            (t, {"bold": True} if k % 2 else {}) for k, t in enumerate(p.split("**")) if t]
        for t, o in runs:
            r = para.add_run()
            r.text = t
            _font(r, o.get("size", size), o.get("color", color), o.get("bold", bold))
    return tb


def box(slide, x, y, w, h, fill=TINT, line=None, rounded=True, radius=0.08):
    shp = slide.shapes.add_shape(MSO_SHAPE.ROUNDED_RECTANGLE if rounded else MSO_SHAPE.RECTANGLE,
                                 Inches(x), Inches(y), Inches(w), Inches(h))
    if rounded:
        shp.adjustments[0] = radius
    shp.fill.solid()
    shp.fill.fore_color.rgb = fill
    if line is None:
        shp.line.fill.background()
    else:
        shp.line.color.rgb = line
        shp.line.width = Pt(1)
    shp.shadow.inherit = False
    return shp


def circle(slide, x, y, d, label, fill=NAVY, color=WHITE, size=16):
    c = slide.shapes.add_shape(MSO_SHAPE.OVAL, Inches(x), Inches(y), Inches(d), Inches(d))
    c.fill.solid()
    c.fill.fore_color.rgb = fill
    c.line.fill.background()
    c.shadow.inherit = False
    tf = c.text_frame
    for side in ("margin_left", "margin_right", "margin_top", "margin_bottom"):
        setattr(tf, side, 0)
    tf.vertical_anchor = MSO_ANCHOR.MIDDLE
    p = tf.paragraphs[0]
    p.alignment = PP_ALIGN.CENTER
    r = p.add_run()
    r.text = label
    _font(r, size, color, True)
    return c


def arrow(slide, x, y, w, h, fill=ACCENT):
    a = slide.shapes.add_shape(MSO_SHAPE.RIGHT_ARROW, Inches(x), Inches(y), Inches(w), Inches(h))
    a.fill.solid()
    a.fill.fore_color.rgb = fill
    a.line.fill.background()
    a.shadow.inherit = False


def image(slide, path, x, y, max_w, max_h, align="center"):
    w, h = Image.open(path).size
    s = min(max_w / w, max_h / h)
    iw, ih = w * s, h * s
    ix = x + (max_w - iw) / 2 if align == "center" else x
    iy = y + (max_h - ih) / 2
    slide.shapes.add_picture(str(path), Inches(ix), Inches(iy), Inches(iw), Inches(ih))
    return ix, iy, iw, ih


def new_slide(kicker=None, title=None, dark=False, notes=""):
    global page
    page += 1
    s = prs.slides.add_slide(BLANK)
    if dark:
        bg = s.background.fill
        bg.solid()
        bg.fore_color.rgb = NAVY
    if title:
        if kicker:
            text(s, 0.6, 0.38, 9, 0.4, kicker, 13, ACCENT, True, margin=0)
        text(s, 0.6, 0.7, 12.1, 0.75, title, 30, NAVY, True, margin=0)
    if not dark:
        text(s, 0.6, 7.0, 8, 0.3, "第 4 組｜你課了多少？", 10, MUTED, margin=0)
        text(s, SW - 1.6, 7.0, 1.0, 0.3, str(page), 10, MUTED, align=PP_ALIGN.RIGHT, margin=0)
    if notes:
        s.notes_slide.notes_text_frame.text = notes
    return s


def demo_card(slide, x, y, w, h, no, title, steps):
    box(slide, x, y, w, h, ACCENT, radius=0.06)
    text(slide, x + 0.25, y + 0.18, w - 0.5, 0.45, f"DEMO {no}　{title}", 18, WHITE, True, margin=0)
    text(slide, x + 0.25, y + 0.7, w - 0.5, h - 0.85, steps, 15, WHITE, space=4, margin=0)


def chip(slide, x, y, w, label, fill):
    b = box(slide, x, y, w, 0.34, fill, radius=0.5)
    tf = b.text_frame
    for side in ("margin_left", "margin_right", "margin_top", "margin_bottom"):
        setattr(tf, side, 0)
    tf.vertical_anchor = MSO_ANCHOR.MIDDLE
    p = tf.paragraphs[0]
    p.alignment = PP_ALIGN.CENTER
    r = p.add_run()
    r.text = label
    _font(r, 12, WHITE, True)


# =====================================================================
# 1 封面
# =====================================================================
s = new_slide(dark=True, notes=(
    "【約 20 秒】大家好，我們是第 4 組，我們的系統叫「你課了多少？」，是一套長庚大學畢業學分與門檻檢視系統。"
    "今天依軟體工程的需求工程、系統建模與架構設計來介紹，中間穿插三段系統展示。"))
text(s, 0.9, 1.7, 11, 0.5, "系統分析與設計　期末專題", 18, RGBColor(0xC9, 0xD6, 0xE5), margin=0)
text(s, 0.9, 2.3, 11.5, 1.2, "你課了多少？", 54, WHITE, True, margin=0)
text(s, 0.9, 3.5, 11.5, 0.7, "長庚大學畢業學分與門檻檢視系統", 28, ACCENT, True, margin=0)
text(s, 0.9, 5.3, 11.5, 0.9, ["第 4 組", "洪維旭、潘清振、黃洺瑋、彭科霖、許恆境"], 18,
     RGBColor(0xE6, 0xEC, 0xF3), space=4, margin=0)

# =====================================================================
# 2 報告流程
# =====================================================================
s = new_slide("AGENDA", "報告流程", notes=(
    "【約 20 秒】報告分六段：先用 5W1H 蒐集需求，再把需求寫成使用案例、用例規格與品質需求；"
    "接著說明評審意見帶來的需求變動；系統建模由上而下，從分層架構拆到元件、部署與類別，"
    "最後三張動態圖各接一段 demo；最後是未來展望。"))
steps = [
    ("1", "需求蒐集", "5W1H"),
    ("2", "需求規格", "使用案例\n用例規格\n品質需求"),
    ("3", "需求變動", "評審意見\n雙主修／輔系\nOpenSpec"),
    ("4", "靜態模型", "分層架構\n元件・部署\n類別圖"),
    ("5", "動態模型", "狀態機・循序\n活動圖\n各接 DEMO"),
    ("6", "未來展望", "未採納意見\n已知限制"),
]
cw, gap = 1.88, 0.17
for i, (n, t, d) in enumerate(steps):
    x = 0.6 + i * (cw + gap)
    hi = i == 4
    box(s, x, 2.1, cw, 3.6, ACCENT if hi else TINT, radius=0.06)
    circle(s, x + 0.25, 2.4, 0.6, n, WHITE if hi else NAVY, ACCENT if hi else WHITE, 20)
    text(s, x + 0.2, 3.25, cw - 0.3, 0.9, t, 19, WHITE if hi else NAVY, True, margin=0)
    text(s, x + 0.2, 4.15, cw - 0.3, 1.4, d.split("\n"), 14, WHITE if hi else INK, space=2, margin=0)
text(s, 0.6, 6.05, 12, 0.5, "理論骨架：軟體工程 Ch4 需求工程、Ch5 系統建模、Ch6 架構設計", 14, MUTED, margin=0)

# =====================================================================
# 3 5W1H
# =====================================================================
s = new_slide("01　需求蒐集", "5W1H：先確認問題真的存在、要做到哪裡", notes=(
    "【約 1 分鐘】Why：各系科目表、通識體育深耕英文門檻分散在不同文件，又依入學年度不同；"
    "他系選修最多採計 12 學分、0.5 學分、替代課程這些細節讓手算容易漏。"
    "Who：主要是大學部學生，寄信服務只負責驗證信。"
    "What：四件事，同時講清楚不做什麼：不串校務系統、不做正式畢業審查。"
    "How：每一項都有可以量的門檻，後面品質需求會再說明。"))
cards = [
    ("Why", "為什麼做", "規則分散在各系科目表與辦法，又依入學年度不同；他系選修上限 12 學分、0.5 學分、替代課程，手算容易漏"),
    ("Who", "誰會用", "大學部學生（學號 B 開頭）\n次要參與者：寄信服務（驗證信）"),
    ("What", "做什麼／不做什麼", "做：修課紀錄、學分與門檻試算、預選排課、雙主修／輔系\n不做：串接校務系統、正式畢業審查"),
    ("Where", "在哪裡用", "網頁系統，桌機與手機瀏覽器都能用"),
    ("When", "何時用", "選課前預排、成績公布後更新、轉系或申請加修時重新檢視"),
    ("How", "如何衡量", "查詢 P95 ≤ 2 秒、越權存取 0 次、20 組測試與人工計算 100% 一致"),
]
cw, ch, gx, gy = 3.9, 2.45, 0.27, 0.27
for i, (k, sub, body) in enumerate(cards):
    x = 0.6 + (i % 3) * (cw + gx)
    y = 1.75 + (i // 3) * (ch + gy)
    box(s, x, y, cw, ch, TINT, radius=0.06)
    text(s, x + 0.25, y + 0.2, 1.6, 0.5, k, 24, ACCENT, True, margin=0)
    text(s, x + 1.55, y + 0.3, cw - 1.8, 0.4, sub, 14, NAVY, True, margin=0)
    text(s, x + 0.25, y + 0.85, cw - 0.5, ch - 1.0, body.split("\n"), 15, INK, space=4, margin=0)

# =====================================================================
# 4 使用案例圖
# =====================================================================
s = new_slide("02　需求規格", "使用案例：學生的五件事", notes=(
    "【約 50 秒】使用案例圖只有一個主要參與者：學生，五個使用案例。"
    "雙主修與輔系沒有獨立成使用案例：登記在基本資料頁，屬於管理帳號；加修進度在進度頁，屬於查詢畢業進度，"
    "所以和實際畫面一致。每個使用案例都對應到功能需求，右邊是對照。"
    "橘色標的是管理修課紀錄，它是所有計算的資料來源，等一下的用例規格就挑它。"))
image(s, FIG / "P01_使用案例圖.png", 0.5, 1.6, 6.9, 5.2)
rows = [
    ("管理帳號", "註冊、登入、基本資料、登記加修", "FR-01、02、11、12"),
    ("管理修課紀錄", "新增、更正、刪除、登錄抵免", "FR-03、04"),
    ("填寫全校共同項目", "通識、體育、深耕、英文門檻", "FR-07"),
    ("查詢畢業進度", "學分、必修、門檻、加修進度", "FR-05、06、08、12"),
    ("預排課表", "志願序、衝堂候補、學分提醒", "FR-10"),
]
for i, (uc, d, fr) in enumerate(rows):
    y = 1.75 + i * 0.93
    hi = i == 1
    box(s, 7.7, y, 5.05, 0.8, RGBColor(0xFD, 0xF1, 0xDB) if hi else TINT, radius=0.1)
    text(s, 7.9, y + 0.08, 3.0, 0.35, uc, 16, NAVY, True, margin=0)
    text(s, 7.9, y + 0.43, 3.4, 0.32, d, 12.5, MUTED, margin=0)
    text(s, 10.9, y + 0.08, 1.75, 0.65, fr, 12.5, ACCENT if hi else NAVY, True,
         align=PP_ALIGN.RIGHT, anchor=MSO_ANCHOR.MIDDLE, margin=0)
text(s, 7.7, 6.45, 5.1, 0.4, "需求共 FR 11 條、QR 3 條、BR 9 條，驗收測試 23 條", 13, MUTED, margin=0)

# =====================================================================
# 5 用例規格書
# =====================================================================
s = new_slide("02　需求規格", "用例規格：新增修課紀錄", notes=(
    "【約 50 秒】用 W2 的七欄格式寫用例規格。主要流程五步；重點在例外路徑："
    "E1 同一門課同一學期已經有紀錄就不新增，E2 必填沒填，E3 儲存失敗保留原資料，E4 取消不產生紀錄。"
    "每條例外都有明確結果，等一下 demo 會實際觸發 E1。"))
spec = [
    ("主要參與者", "學生"),
    ("前置條件", "已登入；已設定學系與入學年度（課程清單依該年度提供）"),
    ("主要流程", "① 開啟我的修課紀錄　② 選課程、學期、狀態　③ 送出\n④ 系統檢查本人權限、必填、同課同學期是否已有紀錄　⑤ 儲存並重算進度"),
    ("例外路徑", "E1 同課同學期已有紀錄 → 不新增，回到 ②\nE2 必填沒填 → 標出欄位　E3 儲存失敗 → 保留原資料　E4 取消 → 不產生紀錄"),
    ("後置條件", "紀錄屬於登入者本人；學分與必修進度已重算；其他學生不受影響"),
    ("業務規則", "BR-01 課程清單依入學年度；BR-03 選「尚未確認」列為待確認"),
]
heights = [0.55, 0.62, 0.98, 0.98, 0.62, 0.62]
y = 1.65
for (k, v), hgt in zip(spec, heights):
    hi = k == "例外路徑"
    box(s, 0.6, y, 2.3, hgt, ACCENT if hi else NAVY, rounded=False)
    text(s, 0.6, y, 2.3, hgt, k, 16, WHITE, True, PP_ALIGN.CENTER, MSO_ANCHOR.MIDDLE)
    box(s, 2.9, y, 9.85, hgt, RGBColor(0xFD, 0xF1, 0xDB) if hi else TINT, rounded=False)
    text(s, 3.1, y, 9.5, hgt, v.split("\n"), 15, INK, anchor=MSO_ANCHOR.MIDDLE, space=2)
    y += hgt + 0.08

# =====================================================================
# 6 品質需求
# =====================================================================
s = new_slide("02　需求規格", "非功能需求：每一條都量得出來", notes=(
    "【約 40 秒】品質需求用四欄結構化：操作、負載條件、指標與門檻、量測環境。"
    "效能：10 人同時各查 10 次，第 95 百分位兩秒內。安全：兩個帳號、七種操作，越權成功次數必須是 0。"
    "正確性：20 組測試資料跟人工計算 100% 一致，用 xUnit 自動化測試。"))
qrs = [
    ("QR-01　效能", "≤ 2 秒", "查詢畢業進度的第 95 百分位",
     "10 位學生同時查詢、各 10 次\n每人 60 筆修課紀錄"),
    ("QR-02　資料隔離", "0 次", "越權存取他人資料的成功次數",
     "2 個測試帳號 × 7 種操作\n每次都應回 403、資料不變"),
    ("QR-03　計算正確性", "100%", "與人工計算的一致率",
     "112～115 每年度 5 組，共 20 組\n含 0.5 學分、他系超過 12 學分"),
]
cw = 3.9
for i, (name, big, label, cond) in enumerate(qrs):
    x = 0.6 + i * (cw + 0.27)
    box(s, x, 1.75, cw, 3.95, TINT, radius=0.05)
    text(s, x + 0.3, 1.95, cw - 0.6, 0.4, name, 16, NAVY, True, margin=0)
    text(s, x + 0.3, 2.45, cw - 0.6, 1.1, big, 54, ACCENT, True, margin=0)
    text(s, x + 0.3, 3.6, cw - 0.6, 0.4, label, 14, INK, True, margin=0)
    text(s, x + 0.3, 4.2, cw - 0.6, 1.3, cond.split("\n"), 13.5, MUTED, space=3, margin=0)
flow = ["操作", "負載條件", "指標與門檻", "量測環境"]
for i, t in enumerate(flow):
    x = 0.6 + i * 3.17
    box(s, x, 6.0, 2.6, 0.55, NAVY, radius=0.5)
    text(s, x, 6.0, 2.6, 0.55, t, 15, WHITE, True, PP_ALIGN.CENTER, MSO_ANCHOR.MIDDLE)
    if i < 3:
        arrow(s, x + 2.72, 6.13, 0.35, 0.3)

# =====================================================================
# 7 評審意見
# =====================================================================
s = new_slide("03　需求變動", "W5 評審意見：每一條都有處置與理由", notes=(
    "【約 50 秒】第 5 週 Demo Day 其他 11 組給了意見，我們每一條都做了決定。"
    "影響最大的是第 5、8 組的雙主修與輔系，直接變成新需求；頁面太亂就精簡；"
    "第 7 組說看不到需求規格，所以這次報告把 FR、QR、BR 都列出來。"
    "自動匯入成績要串校務系統、要個資授權，超出本期範圍，放到未來展望。"))
reviews = [
    ("第 5、8 組", "加入雙主修、輔系；外系選修也能算系選修", "採納", GREEN, "新增 FR-12、BR-10；自填課程可選系選修"),
    ("第 1、11 組", "功能完整，但頁面有點亂、不夠直觀", "採納", GREEN, "拿掉說明小字，全校共同頁改標籤頁"),
    ("第 7 組", "沒列出需求規格，無法跟 demo 比對", "採納", GREEN, "本次列出 FR／QR／BR 與追溯關係"),
    ("第 12 組", "可以更即時地統計", "已涵蓋", BLUE, "儲存紀錄後進度頁即依最新資料重算"),
    ("第 6 組", "各學期建議修課表也可放上系統", "部分", BLUE, "已列出未修必修；完整課表列入展望"),
    ("第 9 組", "淺色背景對比偏低，提示字看不清", "列入改善", GRAY, "介面對比調整，列入未來展望"),
    ("第 2、10 組", "每學期自己填很麻煩；學校會給學分單", "暫不採納", GRAY, "需串接校務系統與個資授權，超出本期"),
]
hx = [0.6, 2.35, 7.05, 8.6]
for j, (t, xx) in enumerate(zip(["評審", "意見", "處置", "做法或理由"], hx)):
    text(s, xx, 1.6, 4, 0.35, t, 13, MUTED, True, margin=0)
for i, (g, op, st, col, how) in enumerate(reviews):
    y = 2.0 + i * 0.68
    box(s, 0.6, y, 12.15, 0.6, TINT if i % 2 == 0 else WHITE, rounded=False)
    text(s, hx[0] + 0.1, y, 1.7, 0.6, g, 14, NAVY, True, anchor=MSO_ANCHOR.MIDDLE, margin=0)
    text(s, hx[1], y, 4.6, 0.6, op, 14, INK, anchor=MSO_ANCHOR.MIDDLE, margin=0)
    chip(s, hx[2], y + 0.13, 1.25, st, col)
    text(s, hx[3], y, 4.1, 0.6, how, 14, INK, anchor=MSO_ANCHOR.MIDDLE, margin=0)

# =====================================================================
# 8 需求變動流程
# =====================================================================
s = new_slide("03　需求變動", "雙主修／輔系：從意見到規格", notes=(
    "【約 50 秒】這是一次完整的需求變更。先決定歸屬：登記加修在基本資料頁，所以併入管理帳號；"
    "加修進度在進度頁，併入查詢畢業進度，使用案例維持 5 個。"
    "接著依規格先行，開 OpenSpec change：提案、規格差異、設計、任務清單，組內確認才實作。"
    "最後同步更新需求、UML 與測試，並寫了新的用例規格「登記加修」，例外路徑如下方。"))
flow = [
    ("評審意見", "第 5、8 組建議加入\n雙主修、輔系條件"),
    ("決定歸屬", "登記 → 管理帳號\n進度 → 查詢畢業進度\n使用案例維持 5 個"),
    ("OpenSpec change", "proposal → specs\n→ design → tasks\n組內確認後才實作"),
    ("同步更新", "FR-12、BR-10\nT-23、T-24\nUML 01、02-1\n02-3、03"),
]
cw = 2.75
for i, (t, d) in enumerate(flow):
    x = 0.6 + i * (cw + 0.38)
    box(s, x, 1.7, cw, 2.35, NAVY if i == 2 else TINT, radius=0.06)
    circle(s, x + 0.2, 1.88, 0.48, str(i + 1), ACCENT, WHITE, 16)
    text(s, x + 0.8, 1.9, cw - 0.9, 0.45, t, 17, WHITE if i == 2 else NAVY, True, margin=0)
    text(s, x + 0.2, 2.55, cw - 0.4, 1.45, d.split("\n"), 14, WHITE if i == 2 else INK, space=2, margin=0)
    if i < 3:
        arrow(s, x + cw + 0.05, 2.7, 0.28, 0.32)
box(s, 0.6, 4.35, 12.15, 2.45, RGBColor(0xFD, 0xF1, 0xDB), radius=0.04)
text(s, 0.85, 4.5, 11.7, 0.45, "新的用例規格：登記加修（屬於「管理帳號」）", 17, NAVY, True, margin=0)
text(s, 0.85, 5.0, 5.6, 1.75, [
    "**主要流程**",
    "開啟基本資料 → 雙主修／輔系選「有」（可同時）→ 選加修學系與申請學年度 → 儲存 → 進度頁出現加修卡片",
], 14, INK, space=3, margin=0)
text(s, 6.75, 5.0, 5.85, 1.75, [
    "**例外路徑**",
    "E2 加修學系是本系、醫學系或兩項同系 → 拒絕儲存",
    "E3 申請學年度不在允許範圍 → 列出可選年度",
    "E4 找不到該年度輔系科目表 → 不做判定",
], 14, INK, space=3, margin=0)

# =====================================================================
# 9 分層架構
# =====================================================================
s = new_slide("04　系統建模・架構", "分層架構：主從式＋四層", notes=(
    "【約 50 秒】系統是瀏覽器對伺服器的主從式架構，伺服器內再分層，每一層只呼叫下一層。"
    "呈現層是 React；API 層是 ASP.NET Core 控制器，負責登入與本人資料隔離；"
    "業務規則層是各個服務，學分、必修、門檻的判定都在這裡；資料層是 EF Core 加 SQL Server，科目表規則用 JSON 匯入。"
    "接下來由上而下，把每一層拆開來看。"))
image(s, FIG / "P03_分層架構圖.png", 0.5, 1.6, 8.6, 5.2)
layers = [
    ("呈現層", "React 19＋Vite\n預排課表存在瀏覽器"),
    ("API 層", "控制器＋Identity\n未登入 401、他人 403"),
    ("業務規則層", "學分、必修、門檻判定\n寄信經 IEmailSender"),
    ("資料層", "EF Core＋SQL Server\n科目表規則 JSON"),
]
for i, (k, v) in enumerate(layers):
    y = 1.75 + i * 1.2
    box(s, 9.35, y, 3.4, 1.05, TINT, radius=0.08)
    text(s, 9.55, y + 0.1, 3.0, 0.4, k, 16, NAVY, True, margin=0)
    text(s, 9.55, y + 0.45, 3.05, 0.6, v.split("\n"), 12.5, INK, space=0, margin=0)
text(s, 9.35, 6.55, 3.4, 0.35, "每一層只呼叫下一層", 14, ACCENT, True, margin=0)

# =====================================================================
# 10 元件圖
# =====================================================================
s = new_slide("04　系統建模・靜態", "元件圖：每一層拆成元件，也是分工邊界", notes=(
    "【約 30 秒】元件圖的上下順序跟分層架構對齊。元件之間用介面溝通：前端呼叫 REST /api，"
    "控制器呼叫服務的方法，服務使用 SAFinalContext 資料表；寄信透過 IEmailSender 介面，可以換成開發信箱。"
    "元件邊界也是我們的分工，右邊是每個元件的負責人。"))
image(s, FIG / "P10_元件圖.png", 0.5, 1.6, 7.6, 5.25)
comps = [
    ("①", "前端 safinal.client", "洪維旭"),
    ("②", "Web API（控制器）", "彭科霖"),
    ("③", "業務規則服務", "許恆境"),
    ("④", "資料存取（EF Core）", "潘清振"),
    ("⑤", "外部介接 IEmailSender", "黃洺瑋"),
]
for i, (n, name, who) in enumerate(comps):
    y = 1.75 + i * 0.86
    box(s, 8.4, y, 4.35, 0.72, TINT, radius=0.1)
    text(s, 8.55, y, 0.5, 0.72, n, 18, ACCENT, True, anchor=MSO_ANCHOR.MIDDLE, margin=0)
    text(s, 9.05, y, 2.65, 0.72, name, 14, NAVY, True, anchor=MSO_ANCHOR.MIDDLE, margin=0)
    text(s, 11.6, y, 1.0, 0.72, who, 13, INK, align=PP_ALIGN.RIGHT, anchor=MSO_ANCHOR.MIDDLE, margin=0)
text(s, 8.4, 6.15, 4.35, 0.7, "改資料表（④）一定會動到判定（③），兩人同開一個 OpenSpec change", 13, MUTED, margin=0)

# =====================================================================
# 11 部署圖
# =====================================================================
s = new_slide("04　系統建模・靜態", "部署圖：元件跑在哪些機器上", notes=(
    "【約 30 秒】瀏覽器以 HTTPS 4567 連到 Vite，/api 的請求代理到 5081 的 Web API；"
    "Web API 以 TCP 1433 連 SQL Server，註冊時以 SMTP 寄驗證信。預排課表只存在學生自己的瀏覽器。"
    "展示時應用程式主機與資料庫主機都在同一台筆電上。"))
image(s, FIG / "P09_部署圖.png", 0.5, 1.6, 12.35, 4.6)
chips = [("HTTPS 4567", "瀏覽器 → Vite"), ("HTTP 5081", "/api 代理"),
         ("TCP 1433", "連 SQL Server"), ("SMTP / TLS", "寄驗證信")]
for i, (k, v) in enumerate(chips):
    x = 0.6 + i * 3.1
    box(s, x, 6.25, 2.85, 0.6, TINT, radius=0.2)
    text(s, x + 0.15, 6.25, 1.4, 0.6, k, 14, NAVY, True, anchor=MSO_ANCHOR.MIDDLE, margin=0)
    text(s, x + 1.45, 6.25, 1.35, 0.6, v, 11.5, INK, anchor=MSO_ANCHOR.MIDDLE, margin=0)

# =====================================================================
# 12 類別圖
# =====================================================================
s = new_slide("04　系統建模・靜態", "類別圖：聚焦修課紀錄", notes=(
    "【約 30 秒】完整類別圖有 24 個類別，這裡只看修課紀錄這一塊。學生擁有零到多筆修課紀錄，"
    "每筆對應一門課程，學分要求用 evaluate 採計修課紀錄。"
    "左下的限制就是 C1：同一學生、同一課程、同一學期只有一筆。程式裡由服務檢查並加上資料庫唯一索引，"
    "下一頁的 demo 會實際觸發它。"))
image(s, FIG / "P04_類別圖_修課紀錄.png", 0.5, 1.6, 12.35, 4.65)
box(s, 0.6, 6.3, 12.15, 0.58, RGBColor(0xFD, 0xF1, 0xDB), radius=0.2)
text(s, 0.85, 6.3, 11.8, 0.58, [[("C1　", {"bold": True, "color": ACCENT}),
                                 ("{（學生, 課程, 修課學期）唯一} → 程式：EnrollmentService 檢查＋資料庫唯一索引（回 409）", {})]],
     15, INK, anchor=MSO_ANCHOR.MIDDLE, margin=0)

# =====================================================================
# 13 狀態機圖＋DEMO 1
# =====================================================================
s = new_slide("05　系統建模・動態", "狀態機圖：一筆修課紀錄的生命週期", notes=(
    "【圖約 40 秒＋demo 約 1 分 30 秒】一筆修課紀錄有四種狀態：修習中、已通過、未通過、尚未確認，"
    "採計方式都不一樣。每條轉換寫成事件、守衛、動作。守衛不成立，轉換就不發生："
    "重複就是 E1，紀錄不屬於自己就是 403。"
    "【DEMO 1】登入 → 修課紀錄頁新增一門課（例如 115-1、修習中）→ 再新增同一門同學期，顯示「同課程同學期已有紀錄」"
    "→ 把原紀錄更正為已通過 → 切到學分進度，看到學分已重算。"))
image(s, FIG / "P08_狀態機圖_修課紀錄.png", 0.5, 1.6, 8.75, 5.25)
text(s, 9.5, 1.75, 3.25, 1.6, [
    "**事件 [守衛] / 動作**",
    "守衛不成立 → 轉換不發生，紀錄停在原狀態",
], 14, INK, space=4, margin=0)
demo_card(s, 9.5, 3.45, 3.25, 3.4, 1, "管理修課紀錄", [
    "① 新增一門課（修習中）",
    "② 重複新增 → E1 被擋",
    "③ 更正為「已通過」",
    "④ 學分進度即時重算",
])

# =====================================================================
# 14 循序圖＋DEMO 2
# =====================================================================
s = new_slide("05　系統建模・動態", "循序圖：查詢畢業進度", notes=(
    "【圖約 40 秒＋demo 約 1 分鐘】學分進度頁送出 GET /api/progress，控制器先確認登入，"
    "交給 ProgressService。服務先找適用的科目表版本：找不到就只回提示，不做判定；"
    "找到才讀規則與本人紀錄，在規則檢查點計算學分、必修與門檻。"
    "【DEMO 2】學分進度頁：總學分圓圈 → 各類別要求、已確認、尚缺、待確認 → 展開系選修看他系 12 學分上限 → 必修清單 → 全校共同門檻。"))
image(s, FIG / "P13_循序圖_查詢畢業進度.png", 0.5, 1.55, 6.5, 5.35)
pts = [
    ("1", "確認登入與本人", "未登入回 401，只算自己的紀錄"),
    ("2", "找適用版本", "依學系、學制、入學年度；沒有就不判定"),
    ("3", "規則檢查點", "去重、他系上限 12、必修與替代、門檻"),
]
for i, (n, t, d) in enumerate(pts):
    y = 1.7 + i * 0.92
    circle(s, 7.3, y + 0.08, 0.5, n, NAVY, WHITE, 15)
    text(s, 7.95, y, 4.8, 0.4, t, 16, NAVY, True, margin=0)
    text(s, 7.95, y + 0.4, 4.8, 0.4, d, 13, INK, margin=0)
demo_card(s, 7.3, 4.6, 5.45, 2.25, 2, "查詢畢業進度", [
    "總學分 → 各類別要求／已確認／尚缺／待確認",
    "展開系選修：他系選修最多採計 12 學分",
    "必修清單與全校共同門檻",
])

# =====================================================================
# 15 活動圖＋DEMO 3
# =====================================================================
s = new_slide("05　系統建模・動態", "活動圖：預選排課依志願序推導", notes=(
    "【圖約 30 秒＋demo 約 1 分鐘】學生把課加入志願或拖進課表後，瀏覽器從第 1 志願往下推導："
    "跟前面志願衝堂或同科目的就標成候補，並寫出被哪一門擋住；其餘排入課表。"
    "推導完估算學分，低於 12 或超過 25 只提醒，不阻止。結果只存在自己的瀏覽器，不會送出選課。"
    "【DEMO 3】預排課表：篩選開課 → 加入兩門衝堂的課 → 第二志願變候補並顯示原因 → 調整志願序 → 學分提醒。"))
image(s, FIG / "P11_活動圖_預選排課.png", 0.5, 1.55, 12.35, 4.15)
box(s, 0.6, 5.85, 12.15, 1.05, ACCENT, radius=0.1)
text(s, 0.85, 5.85, 2.6, 1.05, "DEMO 3　預排課表", 18, WHITE, True, anchor=MSO_ANCHOR.MIDDLE, margin=0)
text(s, 3.5, 5.85, 9.1, 1.05,
     "加入兩門衝堂的課 → 後面的志願變「候補」並寫原因 → 調整志願序 → 學分提醒",
     15, WHITE, anchor=MSO_ANCHOR.MIDDLE, margin=0)

# =====================================================================
# 16 未來展望
# =====================================================================
s = new_slide("06　未來展望", "接下來要做的事", notes=(
    "【約 30 秒】第一是減少手動輸入：串接校務系統需要授權，可以先支援上傳學校學分單。"
    "第二是其他 21 個學系的規則還要逐系人工核對，目前標示為待確認。"
    "另外是評審建議的各學期建議修課表、介面對比，以及還沒完成的效能測試 T-10。"))
items = [
    ("匯入成績或學分單", "第 2、10 組", "減少每學期手動輸入；需校務系統授權，可先支援上傳學分單"),
    ("其他 21 系規則核對", "資料完整度", "每系對照原始科目表並由第二人核對，約 60 小時"),
    ("各學期建議修課表", "第 6 組", "依各系科目表整理，放進學分進度頁"),
    ("介面對比與易讀性", "第 9、11 組", "提高標籤與提示文字對比，資訊更顯眼"),
    ("效能測試 T-10", "QR-01", "準備 10 位 × 60 筆測試資料與 JMeter 腳本"),
]
for i, (t, src, d) in enumerate(items):
    y = 1.7 + i * 1.02
    circle(s, 0.6, y + 0.12, 0.62, str(i + 1), ACCENT if i == 0 else NAVY, WHITE, 18)
    box(s, 1.45, y, 11.3, 0.86, TINT, radius=0.12)
    text(s, 1.7, y, 3.6, 0.86, t, 17, NAVY, True, anchor=MSO_ANCHOR.MIDDLE, margin=0)
    text(s, 5.3, y, 1.6, 0.86, src, 13, ACCENT, True, anchor=MSO_ANCHOR.MIDDLE, margin=0)
    text(s, 6.9, y, 5.7, 0.86, d, 14, INK, anchor=MSO_ANCHOR.MIDDLE, margin=0)

# =====================================================================
# 17 結尾
# =====================================================================
s = new_slide(dark=True, notes="【Q&A】謝謝大家，歡迎提問。")
text(s, 0.9, 2.4, 11.5, 1.2, "謝謝聆聽", 54, WHITE, True, margin=0)
text(s, 0.9, 3.6, 11.5, 0.7, "歡迎提問", 28, ACCENT, True, margin=0)
text(s, 0.9, 5.3, 11.5, 0.9, ["第 4 組｜你課了多少？",
                              "書面報告附完整 UML 圖、用例規格書與追溯矩陣"], 16,
     RGBColor(0xE6, 0xEC, 0xF3), space=4, margin=0)

OUT.parent.mkdir(parents=True, exist_ok=True)
prs.save(OUT)
print("saved", OUT, "slides:", page)
