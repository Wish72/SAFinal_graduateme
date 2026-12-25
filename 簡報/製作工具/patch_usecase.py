"""直接修改既有簡報：第 4 頁改為原始版使用案例圖（含 FR-09），第 8 頁後插入變更後使用案例圖。

用法：python 簡報/製作工具/patch_usecase.py（只需執行一次；會先檢查是否已套用）
"""
from pathlib import Path

HERE = Path(__file__).resolve().parent
src = (HERE / "build_deck.py").read_text(encoding="utf-8")
ns = {"__file__": str(HERE / "build_deck.py")}
exec(src.split("# =====================================================================\n# 1 封面")[0], ns)

from pptx import Presentation  # noqa: E402

PPTX = ns["OUT"]
FIG = ns["FIG"]
prs = Presentation(PPTX)
ns["prs"] = prs
ns["BLANK"] = prs.slide_layouts[6]  # 用本檔自己的版面，避免混入另一份範本
text, box, image = ns["text"], ns["box"], ns["image"]
NAVY, INK, MUTED, ACCENT, TINT = ns["NAVY"], ns["INK"], ns["MUTED"], ns["ACCENT"], ns["TINT"]
RGB = ns["RGBColor"]
PP_ALIGN, MSO_ANCHOR, Inches = ns["PP_ALIGN"], ns["MSO_ANCHOR"], ns["Inches"]
RED = RGB(0xC6, 0x28, 0x28)
PINK = RGB(0xFD, 0xEC, 0xEA)
HI = RGB(0xFD, 0xF1, 0xDB)

assert not any("原始版" in sh.text_frame.text for sh in prs.slides[3].shapes if sh.has_text_frame), "已套用過"

# ---------- 第 4 頁：原始版 ----------
s = prs.slides[3]
shapes = list(s.shapes)
for sh in shapes:
    if sh.has_text_frame and sh.text_frame.text.startswith("使用案例："):
        sh.text_frame.paragraphs[0].runs[0].text = "使用案例：學生的六件事（W2 原始版）"
        for r in sh.text_frame.paragraphs[0].runs[1:]:
            r.text = ""
    elif sh.shape_type == 13 or (sh.left >= Inches(7.6) and sh.top < Inches(6.95)):
        sh._element.getparent().remove(sh._element)
image(s, FIG / "P01a_使用案例圖_原始版.png", 0.5, 1.55, 6.9, 5.35)
rows = [
    ("管理帳號", "註冊、登入、基本資料、刪除帳號", "FR-01、02、11"),
    ("管理修課紀錄", "新增、更正、刪除、登錄抵免", "FR-03、04"),
    ("填寫全校共同項目", "通識、體育、深耕、英文門檻", "FR-07"),
    ("查詢畢業進度", "學分、必修、畢業門檻", "FR-05、06、08"),
    ("預排課表", "志願序、衝堂候補、學分提醒", "FR-10"),
    ("詢問課業規定", "LLM 依法規與科目表回答", "FR-09"),
]
for i, (uc, d, fr) in enumerate(rows):
    y = 1.6 + i * 0.8
    hi = i == 1
    box(s, 7.7, y, 5.05, 0.7, HI if hi else TINT, radius=0.1)
    text(s, 7.9, y + 0.04, 3.0, 0.35, uc, 16, NAVY, True, margin=0)
    text(s, 7.9, y + 0.38, 3.4, 0.3, d, 12.5, MUTED, margin=0)
    text(s, 10.9, y, 1.75, 0.7, fr, 12.5, ACCENT if hi else NAVY, True,
         align=PP_ALIGN.RIGHT, anchor=MSO_ANCHOR.MIDDLE, margin=0)
text(s, 7.7, 6.45, 5.1, 0.4, "原始需求：FR 11 條、QR 4 條、BR 9 條，驗收測試 22 條", 13, MUTED, margin=0)

# ---------- 新增第 9 頁：變更後 ----------
ns["page"] = 8
NOTES9 = (
    "【約 40 秒】這是需求變動後的使用案例圖，紅字是變動的地方。"
    "雙主修、輔系沒有新增使用案例：登記放進管理帳號，加修進度放進查詢畢業進度，對應新的 FR-12。"
    "詢問課業規定（FR-09）因為必要性不高、LLM 服務與金鑰的維運成本超出專題範圍，在 115-12-12 移除，LLM 服務這個參與者也一起拿掉。"
    "所以使用案例從 6 個收斂成 5 個，後面的系統建模都以變更後的版本為準。")
s = ns["new_slide"]("03　需求變動", "變更後的使用案例：新增加修、刪除課業諮詢")
import copy
nsl = s.notes_slide
if nsl.notes_text_frame is None:
    src_body = next(ph for ph in prs.slides[7].notes_slide.placeholders if ph.placeholder_format.type == 2)
    el = copy.deepcopy(src_body._element)
    nsl.shapes._spTree.append(el)
tf = nsl.notes_text_frame
for p in list(tf.paragraphs)[1:]:
    p._p.getparent().remove(p._p)
tf.paragraphs[0].runs[0].text = NOTES9
for r in tf.paragraphs[0].runs[1:]:
    r.text = ""
image(s, FIG / "P01b_使用案例圖_變更後.png", 0.5, 1.55, 7.6, 5.35)
changes = [
    ("＋", "新增", "登記雙主修／輔系", "併入「管理帳號」", "FR-12、BR-10"),
    ("＋", "新增", "加修進度", "併入「查詢畢業進度」", "FR-12、T-23、T-24"),
    ("－", "刪除", "詢問課業規定", "連同 LLM 服務參與者", "FR-09、QR-04、BR-06"),
]
for i, (sym, kind, what, where, codes) in enumerate(changes):
    y = 1.65 + i * 1.3
    box(s, 8.4, y, 4.35, 1.15, PINK, radius=0.08)
    text(s, 8.55, y, 0.5, 1.15, sym, 26, RED, True, anchor=MSO_ANCHOR.MIDDLE, margin=0)
    text(s, 9.05, y + 0.1, 3.6, 0.4, f"{kind}：{what}", 16, RED, True, margin=0)
    text(s, 9.05, y + 0.5, 3.6, 0.3, where, 13, INK, margin=0)
    text(s, 9.05, y + 0.8, 3.6, 0.3, codes, 12.5, MUTED, margin=0)
text(s, 8.4, 5.65, 4.35, 1.2, ["使用案例 6 → 5 個",
                               "現行：FR 11 條、QR 3 條、BR 9 條，驗收測試 23 條"],
     13.5, NAVY, space=4, margin=0)

# 移到第 9 頁（第 8 頁之後）
lst = prs.slides._sldIdLst
ids = list(lst)
lst.remove(ids[-1])
lst.insert(8, ids[-1])

# 之後各頁頁碼 +1
for idx, sl in enumerate(prs.slides, 1):
    if idx <= 9:
        continue
    for sh in sl.shapes:
        if sh.has_text_frame and sh.left > Inches(11) and sh.top >= Inches(6.9) and sh.text_frame.text.strip().isdigit():
            sh.text_frame.paragraphs[0].runs[0].text = str(idx)

prs.save(PPTX)
print("ok", len(prs.slides))
