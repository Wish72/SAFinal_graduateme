"""簡報版橫式泳道活動圖（學生在上、系統在下，流程由左到右），配色仿系統分析與設計課程 CampusFlow 範例。

產出：簡報版/SVG向量檔/P05_活動圖_新增修課紀錄.svg、P11_活動圖_預選排課.svg、P14_活動圖_登記加修與轉系.svg
再執行 render_svg.mjs 轉成 PNG。內容依據：
- P05：原圖 02-2b（用例規格書第二份「新增修課紀錄」）
- P11：原圖 02-8（預選排課）
- P14：原圖 02-1 的基本資料段（登記雙主修、輔系與轉系）
"""
from pathlib import Path

OUT_DIR = Path(__file__).resolve().parent.parent / "SVG向量檔"
INK = "#1f3a5a"
FILL = "#e8f1fa"
EXC_FILL = "#fdf1e3"     # 例外路徑的動作，淡橘底以便講解時指認
EXC_STROKE = "#b8742b"
FS = 22                  # 節點字級
LH = 28                  # 行高


class Diagram:
    def __init__(self, width, lanes):
        """lanes: [(名稱, 高度)]，由上而下。"""
        self.W = width
        self.parts = []
        self.lanes = []
        y = 0
        for name, h in lanes:
            self.lanes.append((name, y, h))
            y += h
        self.H = y

    def add(self, s):
        self.parts.append(s)

    def text_lines(self, cx, cy, text, cls=""):
        lines = text.split("\n")
        y0 = cy - (len(lines) - 1) * LH / 2
        for i, t in enumerate(lines):
            self.add(f'<text x="{cx}" y="{y0 + LH * i}" text-anchor="middle" dominant-baseline="central" {cls}>{t}</text>')

    def box(self, cx, cy, text, w=230, exc=False):
        lines = text.split("\n")
        h = 26 + LH * len(lines)
        fill, stroke = (EXC_FILL, EXC_STROKE) if exc else (FILL, INK)
        self.add(f'<rect x="{cx - w / 2}" y="{cy - h / 2}" width="{w}" height="{h}" rx="16" fill="{fill}" stroke="{stroke}" stroke-width="2"/>')
        self.text_lines(cx, cy, text)
        return h / 2

    def diamond(self, cx, cy, text, w=230, h=96):
        self.add(f'<polygon points="{cx},{cy - h / 2} {cx + w / 2},{cy} {cx},{cy + h / 2} {cx - w / 2},{cy}" fill="#ffffff" stroke="{INK}" stroke-width="2"/>')
        self.text_lines(cx, cy, text)

    def start(self, cx, cy):
        self.add(f'<circle cx="{cx}" cy="{cy}" r="14" fill="{INK}"/>')

    def end(self, cx, cy):
        self.add(f'<circle cx="{cx}" cy="{cy}" r="17" fill="#fff" stroke="{INK}" stroke-width="2.5"/>')
        self.add(f'<circle cx="{cx}" cy="{cy}" r="9" fill="{INK}"/>')

    def path(self, pts, label=None, at=None, anchor="start"):
        d = "M" + " L".join(f"{x},{y}" for x, y in pts)
        self.add(f'<path d="{d}" fill="none" stroke="{INK}" stroke-width="2" marker-end="url(#arrow)"/>')
        if label:
            x, y = at
            self.add(f'<text x="{x}" y="{y}" text-anchor="{anchor}" class="guard">{label}</text>')

    def svg(self, title):
        head = []
        for name, y, h in self.lanes:
            head.append(f'<rect x="1" y="{y + 1}" width="{self.W - 2}" height="{h - 2}" fill="#ffffff" stroke="{INK}" stroke-width="2"/>')
            head.append(f'<rect x="1" y="{y + 1}" width="70" height="{h - 2}" fill="{FILL}" stroke="{INK}" stroke-width="2"/>')
            chars = "".join(f'<tspan x="36" dy="{0 if i == 0 else 30}">{c}</tspan>' for i, c in enumerate(name))
            n = len(name)
            head.append(f'<text x="36" y="{y + h / 2 - (n - 1) * 15}" text-anchor="middle" dominant-baseline="central" class="lane">{chars}</text>')
        return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {self.W} {self.H}" width="{self.W}" height="{self.H}" role="img" aria-label="{title}">
<defs><marker id="arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">
<path d="M0,0 L10,5 L0,10 z" fill="{INK}"/></marker>
<style>text{{font-family:"Microsoft JhengHei",sans-serif;font-size:{FS}px;fill:{INK}}}
.lane{{font-size:24px;font-weight:700}} .guard{{font-size:20px;font-weight:700;fill:{INK}}}</style></defs>
{chr(10).join(head)}
{chr(10).join(self.parts)}
</svg>
'''


def p05():
    """新增修課紀錄：對應 02-2b。"""
    d = Diagram(1720, [("學生", 300), ("系統", 440)])
    SY, MY, EY = 150, 440, 620          # 學生列、系統主列、系統例外列
    d.start(130, SY)
    fill_x, dec_x = 330, 640
    hb = d.box(fill_x, SY, "按「新增」，選擇課程、\n修課學期與修課狀態", w=290)
    d.diamond(dec_x, SY, "送出或取消？", w=220, h=90)
    d.end(900, SY)
    req_x, dup_x, save_x, ok_x = 640, 930, 1220, 1480
    d.diamond(req_x, MY, "必填欄位齊全？", w=240, h=96)
    d.box(340, MY, "E2 標出缺少的欄位", w=240, exc=True)
    d.diamond(dup_x, MY, "同課同學期\n已有紀錄？", w=220, h=110)
    d.box(dup_x, EY, "E1 顯示「同課程同學期\n已有紀錄」，筆數不變", w=310, exc=True)
    d.box(save_x, MY, "儲存紀錄並\n重算學分進度", w=210)
    d.diamond(ok_x, MY, "儲存成功？", w=190, h=90)
    d.box(ok_x, EY, "E3 顯示「儲存失敗」\n保留原有資料", w=260, exc=True)
    d.end(1650, EY)
    d.box(ok_x, SY, "查看更新後的\n列表與進度", w=220)
    d.end(1650, SY)

    d.path([(144, SY), (fill_x - 145, SY)])
    d.path([(fill_x + 145, SY), (dec_x - 110, SY)])
    d.path([(dec_x + 110, SY), (900 - 18, SY)], "〔取消〕E4", (dec_x + 120, SY - 14))
    d.path([(dec_x, SY + 45), (req_x, MY - 48)], "〔送出〕", (dec_x + 12, SY + 110))
    d.path([(req_x - 120, MY), (340 + 120, MY)], "〔否〕", (req_x - 128, MY - 14), "end")
    d.path([(340, MY - 35), (340, SY + hb)])                                   # E2 → 回到填寫
    d.path([(req_x + 120, MY), (dup_x - 110, MY)], "〔是〕", (req_x + 128, MY - 14))
    d.path([(dup_x, MY + 55), (dup_x, EY - 49)], "〔是〕", (dup_x + 12, MY + 95))
    d.path([(dup_x - 155, EY), (178, EY), (178, SY + 20), (fill_x - 145, SY + 20)],
           "回到表單修正", (195, EY - 14))                                     # E1 → 回到填寫
    d.path([(dup_x + 110, MY), (save_x - 105, MY)], "〔否〕", (dup_x + 118, MY - 14))
    d.path([(save_x + 105, MY), (ok_x - 95, MY)])
    d.path([(ok_x, MY + 45), (ok_x, EY - 42)], "〔否〕", (ok_x + 12, MY + 85))
    d.path([(ok_x + 130, EY), (1650 - 18, EY)])
    d.path([(ok_x, MY - 45), (ok_x, SY + 42)], "〔是〕", (ok_x + 12, MY - 85))
    d.path([(ok_x + 110, SY), (1650 - 18, SY)])
    return d.svg("活動圖－新增修課紀錄（簡報版）")


def p11():
    """預選排課：對應 02-8，省略篩選、移除與復原的細節分支。"""
    d = Diagram(2330, [("學生", 280), ("瀏覽器", 450)])
    SY, MY, EY = 140, 410, 610
    d.start(130, SY)
    act_x = 340
    hb = d.box(act_x, SY, "加入志願、拖進課表\n或調整志願順序", w=280)
    der_x, con_x, acc_x, more_x, cre_x, rng_x, save_x = 340, 660, 970, 1250, 1530, 1830, 2110
    d.box(der_x, MY, "取下一個志願\n（從第 1 志願開始）", w=250)
    d.diamond(con_x, MY, "與已排入的課\n衝堂或同科目？", w=300, h=130)
    d.box(con_x, EY, "標為候補，寫出原因", w=260, exc=True)
    d.box(acc_x, MY, "排入週課表", w=180)
    d.diamond(more_x, MY, "還有下一個\n志願？", w=220, h=120)
    d.box(cre_x, MY, "估算學分\n畫出 25 學分線", w=210)
    d.diamond(rng_x, MY, "學分在\n12～25 之間？", w=250, h=130)
    d.box(rng_x, EY, "提醒學分過低或過高\n（不阻止排課）", w=260, exc=True)
    d.box(save_x, MY, "存到本人\n瀏覽器", w=150)
    d.box(save_x, SY, "查看課表結果\n（可按復原）", w=210)
    d.end(2280, SY)

    d.path([(144, SY), (act_x - 140, SY)])
    d.path([(act_x, SY + hb), (der_x, MY - 42)])
    d.path([(der_x + 125, MY), (con_x - 150, MY)])
    d.path([(con_x, MY + 65), (con_x, EY - 28)], "〔是〕", (con_x + 12, MY + 110))
    d.path([(con_x + 150, MY), (acc_x - 90, MY)], "〔否〕", (con_x + 152, MY - 14))
    d.path([(acc_x + 90, MY), (more_x - 110, MY)])
    d.path([(con_x + 130, EY), (more_x, EY), (more_x, MY + 60)])
    d.path([(more_x, MY - 60), (more_x, MY - 105), (der_x + 60, MY - 105), (der_x + 60, MY - 42)],
           "〔是〕", (more_x - 12, MY - 80), "end")
    d.path([(more_x + 110, MY), (cre_x - 105, MY)], "〔否〕", (more_x + 115, MY - 14))
    d.path([(cre_x + 105, MY), (rng_x - 125, MY)])
    d.path([(rng_x, MY + 65), (rng_x, EY - 42)], "〔否〕", (rng_x + 12, MY + 110))
    d.path([(rng_x + 125, MY), (save_x - 75, MY)], "〔是〕", (rng_x + 132, MY - 14))
    d.path([(rng_x + 130, EY), (save_x, EY), (save_x, MY + 42)])
    d.path([(save_x, MY - 42), (save_x, SY + 42)])
    d.path([(save_x + 105, SY), (2280 - 18, SY)])
    return d.svg("活動圖－預選排課（簡報版）")


def p14():
    """登記雙主修、輔系與轉系：對應 02-1 的基本資料段，省略登入與尋找適用對照。"""
    d = Diagram(1720, [("學生", 280), ("系統", 470)])
    SY, MY, EY, BY = 140, 420, 620, 705
    d.start(110, SY)
    a_x, mg_x, f_x, g_x, s_x = 330, 520, 680, 1020, 1400
    ha = d.box(a_x, SY, "修改學系、入學年度\n或加修欄位後儲存", w=270)
    d.diamond(a_x, MY, "學系與已儲存\n不同？", w=240, h=110)
    d.box(a_x, EY, "確認轉系，提醒到\n修課紀錄確認學分抵免", w=290, exc=True)
    d.diamond(mg_x, MY, "", w=40, h=40)
    d.diamond(f_x, MY, "雙主修或輔系\n選「有」？", w=240, h=120)
    hg = d.box(g_x, SY, "選加修學系、申請學年度\n雙主修另選科目表年度", w=320)
    d.diamond(g_x, MY, "通過加修驗證？\n兩項學系不可重複", w=330, h=130)
    d.box(g_x, EY, "拒絕儲存，在欄位顯示\n錯誤，原資料不變", w=300, exc=True)
    d.box(s_x, MY, "儲存基本資料\n與加修", w=200)
    d.box(s_x, SY, "查看學分進度\n（含加修進度）", w=220)
    d.end(1620, SY)

    d.path([(124, SY), (a_x - 135, SY)])
    d.path([(a_x, SY + ha), (a_x, MY - 56)])
    d.path([(a_x, MY + 55), (a_x, EY - 42)], "〔是〕轉系", (a_x + 12, MY + 100))
    d.path([(a_x + 120, MY), (mg_x - 20, MY)], "〔否〕", (a_x + 124, MY - 14))
    d.path([(a_x + 145, EY), (mg_x, EY), (mg_x, MY + 20)])
    d.path([(mg_x + 20, MY), (f_x - 120, MY)])
    d.path([(f_x, MY - 60), (f_x, SY), (g_x - 160, SY)], "〔是〕", (f_x + 12, MY - 95))
    d.path([(f_x, MY + 60), (f_x, BY), (s_x, BY), (s_x, MY + 42)], "〔否〕", (f_x + 12, MY + 95))
    d.add(f'<text x="1050" y="{BY - 12}" class="guard">清除該項加修欄位</text>')
    d.path([(g_x, SY + hg), (g_x, MY - 65)])
    d.path([(g_x, MY + 65), (g_x, EY - 42)], "〔否〕", (g_x + 12, MY + 105))
    d.path([(g_x - 150, EY), (830, EY), (830, SY + 75), (g_x - 120, SY + 75), (g_x - 120, SY + hg)],
           "回到欄位修正", (842, EY - 60))
    d.path([(g_x + 165, MY), (s_x - 100, MY)], "〔是〕", (g_x + 172, MY - 14))
    d.path([(s_x, MY - 42), (s_x, SY + 42)])
    d.path([(s_x + 110, SY), (1620 - 18, SY)])
    return d.svg("活動圖－登記雙主修、輔系與轉系（簡報版）")


if __name__ == "__main__":
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    for name, fn in [("P05_活動圖_新增修課紀錄", p05), ("P11_活動圖_預選排課", p11), ("P14_活動圖_登記加修與轉系", p14)]:
        (OUT_DIR / f"{name}.svg").write_text(fn(), encoding="utf-8")
        print("saved", name)
