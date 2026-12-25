"""Hand-laid-out swimlane activity diagram for 用例規格書第二份「新增修課紀錄」.

Outputs: UML圖/SVG向量檔/02-2b_活動圖_新增修課紀錄_泳道版.svg
Then render_swimlane.mjs wraps it with the standard header/footer and saves the PNG.
"""
from pathlib import Path

OUT = Path(__file__).resolve().parent.parent / "SVG向量檔" / "02-2b_活動圖_新增修課紀錄_泳道版.svg"

W, H = 1140, 1360
LANE_X = 470          # boundary between 學生 and 系統
SX, MX, EX = 235, 660, 990   # student / system main / system exception centre x
INK = "#172c43"
LINE = "#5d7186"

parts = []
add = parts.append


def box(cx, cy, text, kind="sys", w=250, h=None):
    lines = text.split("\n")
    h = h or 22 + 22 * len(lines)
    fill, stroke = {
        "stu": ("#ffffff", "#788b9c"),
        "sys": ("#eef5fc", "#416b95"),
        "err": ("#fff1ed", "#b56950"),
        "ok": ("#eaf6f3", "#28796d"),
    }[kind]
    add(f'<rect x="{cx-w/2}" y="{cy-h/2}" width="{w}" height="{h}" rx="12" fill="{fill}" stroke="{stroke}" stroke-width="1.6"/>')
    y0 = cy - (len(lines) - 1) * 11
    for i, t in enumerate(lines):
        add(f'<text x="{cx}" y="{y0+22*i}" text-anchor="middle" dominant-baseline="middle">{t}</text>')
    return h


def diamond(cx, cy, text="", w=210, h=74):
    pts = f"{cx},{cy-h/2} {cx+w/2},{cy} {cx},{cy+h/2} {cx-w/2},{cy}"
    fill, stroke = ("#fff7e7", "#b5893b") if text else ("#ffffff", "#788b9c")
    add(f'<polygon points="{pts}" fill="{fill}" stroke="{stroke}" stroke-width="1.6"/>')
    if text:
        add(f'<text x="{cx}" y="{cy}" text-anchor="middle" dominant-baseline="middle" fill="#573c13">{text}</text>')


def start(cx, cy):
    add(f'<circle cx="{cx}" cy="{cy}" r="11" fill="{INK}"/>')


def end(cx, cy):
    add(f'<circle cx="{cx}" cy="{cy}" r="13" fill="#fff" stroke="{INK}" stroke-width="2"/>')
    add(f'<circle cx="{cx}" cy="{cy}" r="7" fill="{INK}"/>')


def path(points, label=None, at=None, anchor="start"):
    d = "M" + " L".join(f"{x},{y}" for x, y in points)
    add(f'<path d="{d}" fill="none" stroke="{LINE}" stroke-width="1.6" marker-end="url(#arrow)"/>')
    if label:
        x, y = at
        add(f'<text x="{x}" y="{y}" text-anchor="{anchor}" class="guard">{label}</text>')


# --- lanes -------------------------------------------------------------
add(f'<rect x="1" y="1" width="{LANE_X-1}" height="{H-2}" fill="#f8fafc" stroke="#7b91a8" stroke-width="1.5"/>')
add(f'<rect x="{LANE_X}" y="1" width="{W-LANE_X-1}" height="{H-2}" fill="#f3f7fb" stroke="#416b95" stroke-width="1.5"/>')
add(f'<rect x="1" y="1" width="{LANE_X-1}" height="44" fill="#e4ebf2" stroke="#7b91a8" stroke-width="1.5"/>')
add(f'<rect x="{LANE_X}" y="1" width="{W-LANE_X-1}" height="44" fill="#dce8f4" stroke="#416b95" stroke-width="1.5"/>')
add(f'<text x="{LANE_X/2}" y="24" text-anchor="middle" dominant-baseline="middle" class="lane">學生</text>')
add(f'<text x="{(LANE_X+W)/2}" y="24" text-anchor="middle" dominant-baseline="middle" class="lane">系統</text>')

# --- rows (y centres) --------------------------------------------------
Y = dict(start=80, open=140, load=215, add=290, merge=360, fill=435, decide=525,
         req=630, dup=740, rep=850, save=950, saved=1040, recalc=1135, view=1220, end=1295)

start(SX, Y["start"])
box(SX, Y["open"], "1. 開啟我的修課紀錄", "stu")
box(MX, Y["load"], "1. 以登入身分載入本人紀錄")
box(SX, Y["add"], "2. 按「新增」", "stu")
diamond(SX, Y["merge"], w=40, h=40)
box(SX, Y["fill"], "2. 選擇課程、修課學期\n與修課狀態", "stu")
diamond(SX, Y["decide"], "3. 送出或取消？")
box(EX, Y["decide"], "E4. 關閉表單、不送出\n不產生任何紀錄", "err", w=220)
end(EX, Y["decide"] + 62)
diamond(MX, Y["req"], "4. 必填欄位齊全？", w=230)
box(EX, Y["req"], "E2. 標出缺少的欄位", "err", w=220)
diamond(MX, Y["dup"], "4. 同課同學期已有紀錄？", w=270, h=80)
box(EX, Y["dup"], "E1. 顯示「同課程同學期\n已有紀錄」，筆數不變", "err", w=220)
diamond(MX, Y["rep"], "4. 其他學期已通過或修習中？", w=320, h=84)
box(EX, Y["rep"], "E5. 顯示已通過或修習中\n的學期，筆數不變", "err", w=220)
box(MX, Y["save"], "5. 儲存紀錄（屬於登入者）")
diamond(MX, Y["saved"], "儲存成功？")
box(EX, Y["saved"], "E3. 顯示「儲存失敗」\n保留原有資料", "err", w=220)
end(EX, Y["saved"] + 72)
box(MX, Y["recalc"], "5. 重新計算學分與必修進度", "ok")
box(SX, Y["view"], "6. 查看更新後的列表與進度", "stu")
end(SX, Y["end"])

# --- flows -------------------------------------------------------------
path([(SX, Y["start"] + 11), (SX, Y["open"] - 22)])
path([(SX + 125, Y["open"]), (MX, Y["open"]), (MX, Y["load"] - 22)])                      # 學生 → 系統
path([(MX, Y["load"] + 22), (MX, Y["add"]), (SX + 125, Y["add"])])                        # 系統 → 學生
path([(SX, Y["add"] + 22), (SX, Y["merge"] - 20)])
path([(SX, Y["merge"] + 20), (SX, Y["fill"] - 33)])
path([(SX, Y["fill"] + 33), (SX, Y["decide"] - 37)])
path([(SX + 105, Y["decide"]), (EX - 110, Y["decide"])], "〔取消〕", (SX + 120, Y["decide"] - 10))
path([(EX, Y["decide"] + 33), (EX, Y["decide"] + 49)])
path([(SX, Y["decide"] + 37), (SX, Y["req"]), (MX - 115, Y["req"])], "〔送出〕", (SX + 12, Y["req"] - 10))
path([(MX + 115, Y["req"]), (EX - 110, Y["req"])], "〔否〕", (MX + 122, Y["req"] - 10))
path([(MX, Y["req"] + 37), (MX, Y["dup"] - 40)], "〔是〕", (MX + 10, Y["req"] + 62))
path([(MX + 135, Y["dup"]), (EX - 110, Y["dup"])], "〔是〕", (MX + 140, Y["dup"] - 10))
path([(MX, Y["dup"] + 40), (MX, Y["rep"] - 42)], "〔否〕", (MX + 10, Y["dup"] + 62))
path([(MX + 160, Y["rep"]), (EX - 110, Y["rep"])], "〔是〕", (MX + 163, Y["rep"] - 10))
path([(MX, Y["rep"] + 42), (MX, Y["save"] - 22)], "〔否〕", (MX + 10, Y["rep"] + 62))
# E1 / E2 → back to merge (回到步驟 2 修正)
RX = W - 22
path([(EX + 110, Y["req"]), (RX, Y["req"]), (RX, Y["merge"]), (SX + 20, Y["merge"])],
     "回到步驟 2 修正", (RX - 10, Y["merge"] - 10), "end")
path([(EX + 110, Y["dup"]), (RX, Y["dup"]), (RX, Y["req"] + 2)])
path([(EX + 110, Y["rep"]), (RX, Y["rep"]), (RX, Y["dup"] + 2)])
path([(MX, Y["save"] + 22), (MX, Y["saved"] - 37)])
path([(MX + 105, Y["saved"]), (EX - 110, Y["saved"])], "〔否〕", (MX + 112, Y["saved"] - 10))
path([(EX, Y["saved"] + 33), (EX, Y["saved"] + 59)])
path([(MX, Y["saved"] + 37), (MX, Y["recalc"] - 22)], "〔是〕", (MX + 10, Y["saved"] + 60))
path([(MX, Y["recalc"] + 22), (MX, Y["view"]), (SX + 125, Y["view"])])                    # 系統 → 學生
path([(SX, Y["view"] + 22), (SX, Y["end"] - 13)])

svg = f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}" height="{H}" role="img"
 aria-label="活動圖－新增修課紀錄（泳道版）">
<defs><marker id="arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="8" markerHeight="8" orient="auto-start-reverse">
<path d="M0,0 L10,5 L0,10 z" fill="{LINE}"/></marker>
<style>text{{font-family:"Microsoft JhengHei",sans-serif;font-size:16px;fill:{INK}}}
.lane{{font-size:19px;font-weight:700}} .guard{{font-size:15px;fill:#573c13;font-weight:600}}</style></defs>
{chr(10).join(parts)}
</svg>
'''
OUT.write_text(svg, encoding="utf-8")
print("saved", OUT)
