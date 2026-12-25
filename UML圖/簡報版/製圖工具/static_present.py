"""簡報版手排 SVG（P01、P01a、P01b、P03、P04、P08、P09、P10、P12），配色仿系統分析與設計課程 CampusFlow 範例。

產出：簡報版/SVG向量檔/ 下對應的 .svg
再執行 render_present.mjs 轉成 PNG。內容依據：
- P01：原圖 01（5 個使用案例）；P01a、P01b：需求變更前後使用案例圖
- P04：原圖 03 的 Student、Enrollment、Course、CreditRequirement、MinorRule 與限制 C1
"""
from pathlib import Path

OUT_DIR = Path(__file__).resolve().parent.parent / "SVG向量檔"
INK = "#1f3a5a"
FILL = "#e8f1fa"
FOCUS_FILL, FOCUS_STROKE = "#fde9c4", "#b8742b"


def wrap(w, h, title, body):
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}" role="img" aria-label="{title}">
<defs>
<marker id="open" viewBox="0 0 12 12" refX="11" refY="6" markerWidth="12" markerHeight="12" orient="auto"><path d="M1,1 L11,6 L1,11" fill="none" stroke="{INK}" stroke-width="1.6"/></marker>
<style>text{{font-family:"Microsoft JhengHei",sans-serif;font-size:24px;fill:{INK}}}
.b{{font-weight:700}} .s{{font-size:21px}} .m{{font-size:22px}}</style></defs>
{body}
</svg>
'''


def actor(cx, top, name):
    return (f'<circle cx="{cx}" cy="{top + 20}" r="20" fill="{FILL}" stroke="{INK}" stroke-width="2.5"/>'
            f'<line x1="{cx}" y1="{top + 40}" x2="{cx}" y2="{top + 95}" stroke="{INK}" stroke-width="2.5"/>'
            f'<line x1="{cx - 34}" y1="{top + 60}" x2="{cx + 34}" y2="{top + 60}" stroke="{INK}" stroke-width="2.5"/>'
            f'<line x1="{cx}" y1="{top + 95}" x2="{cx - 28}" y2="{top + 135}" stroke="{INK}" stroke-width="2.5"/>'
            f'<line x1="{cx}" y1="{top + 95}" x2="{cx + 28}" y2="{top + 135}" stroke="{INK}" stroke-width="2.5"/>'
            f'<text x="{cx}" y="{top + 172}" text-anchor="middle">{name}</text>')


def p01():
    W, H = 1180, 800
    p = []
    bx0, bx1, by0, by1 = 330, 830, 30, 770
    p.append(f'<rect x="{bx0}" y="{by0}" width="{bx1 - bx0}" height="{by1 - by0}" fill="#ffffff" stroke="{INK}" stroke-width="2.5"/>')
    p.append(f'<text x="{(bx0 + bx1) / 2}" y="{by0 + 42}" text-anchor="middle" class="b">畢業進度檢視系統</text>')
    cases = ["管理帳號", "管理修課紀錄", "填寫全校共同項目", "查詢畢業進度", "預排課表"]
    cx, rx, ry = (bx0 + bx1) / 2, 185, 50
    ys = [150 + i * 140 for i in range(len(cases))]
    ax, ay = 150, 400          # 學生
    for name, cy in zip(cases, ys):
        p.append(f'<line x1="{ax + 40}" y1="{ay + 60}" x2="{cx - rx}" y2="{cy}" stroke="{INK}" stroke-width="2"/>')
    p.append(f'<line x1="{cx + rx}" y1="{ys[0]}" x2="{1010}" y2="{ys[0]}" stroke="{INK}" stroke-width="2"/>')
    for name, cy in zip(cases, ys):
        fill, stroke, sw = (FOCUS_FILL, FOCUS_STROKE, 3.5) if name == "管理修課紀錄" else (FILL, INK, 2.5)
        p.append(f'<ellipse cx="{cx}" cy="{cy}" rx="{rx}" ry="{ry}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}"/>')
        p.append(f'<text x="{cx}" y="{cy}" text-anchor="middle" dominant-baseline="central">{name}</text>')
    p.append(actor(ax, ay - 60 + 0, "學生"))
    p.append(actor(1060, ys[0] - 80, "寄信服務"))
    return wrap(W, H, "使用案例圖（簡報版）", "\n".join(p))


def p01_old():
    W, H = 1180, 980
    p = []
    bx0, bx1, by0, by1 = 330, 830, 30, 930
    p.append(f'<rect x="{bx0}" y="{by0}" width="{bx1 - bx0}" height="{by1 - by0}" fill="#ffffff" stroke="{INK}" stroke-width="2.5"/>')
    p.append(f'<text x="{(bx0 + bx1) / 2}" y="{by0 + 42}" text-anchor="middle" class="b">畢業進度檢視系統</text>')
    cases = ["管理帳號", "管理修課紀錄", "填寫全校共同項目", "查詢畢業進度", "預排課表", "詢問課業規定"]
    cx, rx, ry = (bx0 + bx1) / 2, 185, 50
    ys = [150 + i * 140 for i in range(len(cases))]
    ax, ay = 150, 400
    for cy in ys:
        p.append(f'<line x1="{ax + 40}" y1="{ay + 60}" x2="{cx - rx}" y2="{cy}" stroke="{INK}" stroke-width="2"/>')
    for cy in (ys[0], ys[-1]):
        p.append(f'<line x1="{cx + rx}" y1="{cy}" x2="1010" y2="{cy}" stroke="{INK}" stroke-width="2"/>')
    for name, cy in zip(cases, ys):
        fill, stroke, sw = (FOCUS_FILL, FOCUS_STROKE, 3.5) if name == "管理修課紀錄" else (FILL, INK, 2.5)
        p.append(f'<ellipse cx="{cx}" cy="{cy}" rx="{rx}" ry="{ry}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}"/>')
        p.append(f'<text x="{cx}" y="{cy}" text-anchor="middle" dominant-baseline="central">{name}</text>')
    p.append(actor(ax, ay - 60, "學生"))
    p.append(actor(1060, ys[0] - 80, "寄信服務"))
    p.append(actor(1060, ys[-1] - 80, "LLM 服務"))
    return wrap(W, H, "使用案例圖（原始版）", "\n".join(p))


def p01_changed():
    W, H = 1500, 1040
    p = []
    bx0, bx1, by0, by1 = 330, 830, 30, 930
    red, light_red = "#c62828", "#fdecea"
    p.append(f'<rect x="{bx0}" y="{by0}" width="{bx1 - bx0}" height="{by1 - by0}" fill="#ffffff" stroke="{INK}" stroke-width="2.5"/>')
    p.append(f'<text x="{(bx0 + bx1) / 2}" y="{by0 + 42}" text-anchor="middle" class="b">畢業進度檢視系統</text>')
    cases = ["管理帳號", "管理修課紀錄", "填寫全校共同項目", "查詢畢業進度", "預排課表"]
    cx, rx, ry = (bx0 + bx1) / 2, 185, 50
    ys = [150 + i * 140 for i in range(len(cases))]
    retired_y = 850
    ax, ay = 150, 400
    for cy in [*ys, retired_y]:
        p.append(f'<line x1="{ax + 40}" y1="{ay + 60}" x2="{cx - rx}" y2="{cy}" stroke="{INK}" stroke-width="2"/>')
    p.append(f'<line x1="{cx + rx}" y1="{ys[0]}" x2="1010" y2="{ys[0]}" stroke="{INK}" stroke-width="2"/>')
    for name, cy in zip(cases, ys):
        fill, stroke, sw = (FOCUS_FILL, FOCUS_STROKE, 3.5) if name == "管理修課紀錄" else (FILL, INK, 2.5)
        p.append(f'<ellipse cx="{cx}" cy="{cy}" rx="{rx}" ry="{ry}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}"/>')
        p.append(f'<text x="{cx}" y="{cy}" text-anchor="middle" dominant-baseline="central">{name}</text>')
    p.append(actor(ax, ay - 60, "學生"))
    p.append(actor(1060, ys[0] - 80, "寄信服務"))

    # FR-12 新增項目標註放在原使用案例與右側角色下方。
    def note(x0, y0, w, label, lx, ly):
        p.append(f'<line x1="{lx}" y1="{ly}" x2="{x0}" y2="{y0 + 28}" stroke="{red}" stroke-width="2" stroke-dasharray="8 6"/>')
        p.append(f'<rect x="{x0}" y="{y0}" width="{w}" height="56" rx="8" fill="{light_red}" stroke="{red}" stroke-width="2.5"/>')
        p.append(f'<text x="{x0 + 18}" y="{y0 + 28}" dominant-baseline="central" style="fill:{red};font-size:22px;font-weight:700">{label}</text>')
    note(890, 268, 370, "＋ 登記雙主修／輔系（FR-12）", cx + 150, ys[0] + 29)
    note(890, ys[3] - 28, 270, "＋ 加修進度（FR-12）", cx + rx, ys[3])

    # 已刪除的使用案例以紅色虛線橢圓與刪除線保留變更痕跡。
    p.append(f'<ellipse cx="{cx}" cy="{retired_y}" rx="{rx}" ry="{ry}" fill="{light_red}" stroke="{red}" stroke-width="2.5" stroke-dasharray="10 7"/>')
    p.append(f'<text x="{cx}" y="{retired_y}" text-anchor="middle" dominant-baseline="central" style="fill:{red}">詢問課業規定</text>')
    p.append(f'<line x1="{cx - 100}" y1="{retired_y}" x2="{cx + 100}" y2="{retired_y}" stroke="{red}" stroke-width="2.5"/>')
    p.append(f'<text x="900" y="{retired_y - 18}" style="fill:{red};font-size:22px;font-weight:700">刪除（FR-09）</text>')
    p.append(f'<line x1="{cx + rx}" y1="{retired_y}" x2="1226" y2="{retired_y}" stroke="{red}" stroke-width="2" stroke-dasharray="10 7"/>')

    # LLM 服務以紅色角色和叉號表示移除。
    p.append(f'<circle cx="1260" cy="{retired_y - 60}" r="20" fill="{light_red}" stroke="{red}" stroke-width="2.5"/>')
    p.append(f'<line x1="1260" y1="{retired_y - 40}" x2="1260" y2="{retired_y + 15}" stroke="{red}" stroke-width="2.5"/>')
    p.append(f'<line x1="1226" y1="{retired_y - 20}" x2="1294" y2="{retired_y - 20}" stroke="{red}" stroke-width="2.5"/>')
    p.append(f'<line x1="1260" y1="{retired_y + 15}" x2="1232" y2="{retired_y + 55}" stroke="{red}" stroke-width="2.5"/>')
    p.append(f'<line x1="1260" y1="{retired_y + 15}" x2="1288" y2="{retired_y + 55}" stroke="{red}" stroke-width="2.5"/>')
    p.append(f'<text x="1260" y="{retired_y + 92}" text-anchor="middle" style="fill:{red}">LLM 服務</text>')
    p.append(f'<line x1="1247" y1="{retired_y - 73}" x2="1273" y2="{retired_y - 47}" stroke="{red}" stroke-width="4"/>')
    p.append(f'<line x1="1273" y1="{retired_y - 73}" x2="1247" y2="{retired_y - 47}" stroke="{red}" stroke-width="4"/>')

    p.append(f'<text x="1240" y="1010" style="fill:{red};font-size:22px;font-weight:700">紅字＝需求變動</text>')
    return wrap(W, H, "使用案例圖（變更後）", "\n".join(p))


def cls(x, y, w, name, attrs, ops, fill=FILL, stroke=INK):
    """UML 類別框：名稱／屬性／操作三格；回傳 (svg, 高度)。"""
    hn, line = 58, 36
    ha = 18 + line * max(len(attrs), 1)
    ho = 18 + line * max(len(ops), 1)
    h = hn + ha + ho
    s = [f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{fill}" stroke="{stroke}" stroke-width="2.5"/>',
         f'<line x1="{x}" y1="{y + hn}" x2="{x + w}" y2="{y + hn}" stroke="{INK}" stroke-width="2"/>',
         f'<line x1="{x}" y1="{y + hn + ha}" x2="{x + w}" y2="{y + hn + ha}" stroke="{INK}" stroke-width="2"/>',
         f'<text x="{x + w / 2}" y="{y + hn / 2}" text-anchor="middle" dominant-baseline="central" class="b">{name}</text>']
    for i, a in enumerate(attrs):
        s.append(f'<text x="{x + 18}" y="{y + hn + 9 + line * i + line / 2}" dominant-baseline="central" class="m">{a}</text>')
    for i, o in enumerate(ops):
        s.append(f'<text x="{x + 18}" y="{y + hn + ha + 9 + line * i + line / 2}" dominant-baseline="central" class="m">{o}</text>')
    return "\n".join(s), h


def p04():
    W, H = 1600, 900
    p = []
    sx, ex, cx, top, w = 30, 580, 1130, 60, 440
    s_svg, s_h = cls(sx, top, w, "學生 Student",
                     ["+學號: string", "+系所: string", "+雙主修學系: string（可空）", "+輔系學系: string（可空）"],
                     ["+addEnrollment(課程, 學期, 狀態)", "+updateProfile(基本資料, 加修)"])
    e_svg, e_h = cls(ex, top, w, "修課紀錄 Enrollment",
                     ["+修課學期: string", "+修課狀態: CourseStatus", "+抵免結果（可空）"],
                     ["+correct(學期, 狀態)", "+registerCreditTransfer(結果, 對象)"])
    c_svg, c_h = cls(cx, top, w, "課程 Course", ["+學分: decimal"], ["+isSameCourse(課程): bool"])
    ry = 540
    r_svg, r_h = cls(ex, ry, w, "學分要求 CreditRequirement", ["+學分類別: string", "+最低學分: decimal"], ["+evaluate(修課紀錄[]): 學分結果"])
    m_svg, m_h = cls(sx, ry, w, "輔系規則 MinorRule", ["+加修學系: string", "+至少修習學分: decimal"], ["+evaluate(修課紀錄[]): 輔系進度"],
                     fill=FOCUS_FILL, stroke=FOCUS_STROKE)
    p += [s_svg, e_svg, c_svg, r_svg, m_svg]
    ly = top + 120
    # 組合：學生 ◆— 修課紀錄
    dx = sx + w
    p.append(f'<polygon points="{dx},{ly} {dx + 18},{ly - 10} {dx + 36},{ly} {dx + 18},{ly + 10}" fill="{INK}"/>')
    p.append(f'<line x1="{dx + 36}" y1="{ly}" x2="{ex}" y2="{ly}" stroke="{INK}" stroke-width="2.5"/>')
    p.append(f'<text x="{dx + 14}" y="{ly + 38}" class="s">1</text>')
    p.append(f'<text x="{ex - 12}" y="{ly + 38}" text-anchor="end" class="s">0..*</text>')
    p.append(f'<text x="{(dx + ex) / 2}" y="{ly - 18}" text-anchor="middle" class="s">擁有</text>')
    # 關聯：修課紀錄 — 課程
    p.append(f'<line x1="{ex + w}" y1="{ly}" x2="{cx}" y2="{ly}" stroke="{INK}" stroke-width="2.5"/>')
    p.append(f'<text x="{ex + w + 12}" y="{ly + 38}" class="s">0..*</text>')
    p.append(f'<text x="{cx - 12}" y="{ly + 38}" text-anchor="end" class="s">1</text>')
    p.append(f'<text x="{(ex + w + cx) / 2}" y="{ly - 18}" text-anchor="middle" class="s">修習</text>')
    # 關聯：學生 — 輔系規則（FR-12）
    mx0 = sx + w / 2
    p.append(f'<line x1="{mx0}" y1="{top + s_h}" x2="{mx0}" y2="{ry}" stroke="{FOCUS_STROKE}" stroke-width="2.5"/>')
    p.append(f'<text x="{mx0 - 14}" y="{top + s_h + 32}" text-anchor="end" class="s">0..*</text>')
    p.append(f'<text x="{mx0 - 14}" y="{ry - 14}" text-anchor="end" class="s">0..1</text>')
    p.append(f'<text x="{mx0 + 16}" y="{(top + s_h + ry) / 2 + 8}" class="s">登記輔系時適用</text>')
    # 依賴：學分要求 ⋯> 修課紀錄
    mx = ex + w / 2
    p.append(f'<line x1="{mx}" y1="{ry}" x2="{mx}" y2="{top + e_h + 4}" stroke="{INK}" stroke-width="2.2" stroke-dasharray="10 7" marker-end="url(#open)"/>')
    p.append(f'<text x="{mx + 16}" y="{(ry + top + e_h) / 2 + 8}" class="s">«use» 採計</text>')
    # 限制 C1
    nx, ny = cx + 20, 600
    p.append(f'<text x="{nx}" y="{ny}" class="m">{{ 同一學生、同一課程、</text>')
    p.append(f'<text x="{nx + 14}" y="{ny + 36}" class="m">同一學期只有一筆修課紀錄 }}</text>')
    p.append(f'<line x1="{nx + 120}" y1="{ny - 30}" x2="{ex + w}" y2="{top + e_h - 40}" stroke="{INK}" stroke-width="1.8" stroke-dasharray="4 6"/>')
    # 圖例
    p.append(f'<rect x="{cx + 20}" y="{H - 70}" width="34" height="24" fill="{FOCUS_FILL}" stroke="{FOCUS_STROKE}" stroke-width="2"/>')
    p.append(f'<text x="{cx + 66}" y="{H - 50}" class="s">需求變動新增（雙主修／輔系，FR-12）</text>')
    return wrap(W, H, "類別圖－修課紀錄與加修（簡報版）", "\n".join(p))


def p03():
    """分層架構：依 SAFinal 實際的 Controllers／Services／Data 分層，仿課程範例的堆疊方塊。"""
    W = 1640
    layers = [
        ("呈現層　React 前端（瀏覽器）", ["修課紀錄頁", "學分進度頁", "全校共同頁", "預排課表\n（存在瀏覽器）"]),
        ("API 層　ASP.NET Core 控制器", ["登入驗證與\n本人資料隔離", "Enrollments\nController", "Progress\nController", "Profile／Common\nController"]),
        ("業務規則層　服務", ["修課紀錄服務\nEnrollmentService", "學分採計與必修檢核\nProgressService", "門檻與全校共同\nCommonService", "規則版本對照\nCurriculumResolver"]),
        ("資料層", ["EF Core", "SQL Server\n（帳號、修課紀錄）", "規則 JSON\n（科目表、共同規則）"]),
    ]
    p = []
    lx, lw, lh, gap, top = 40, 1280, 170, 34, 30
    for i, (title, boxes) in enumerate(layers):
        y = top + i * (lh + gap)
        fill = FILL if i % 2 == 0 else "#ffffff"
        p.append(f'<rect x="{lx + 10}" y="{y + 10}" width="{lw}" height="{lh}" fill="#a9c8e6"/>')
        p.append(f'<rect x="{lx}" y="{y}" width="{lw}" height="{lh}" fill="{fill}" stroke="{INK}" stroke-width="2.5"/>')
        p.append(f'<text x="{lx + 20}" y="{y + 34}" class="b">{title}</text>')
        n = len(boxes)
        bw = (lw - 40 - (n - 1) * 24) / n
        for j, b in enumerate(boxes):
            bx = lx + 20 + j * (bw + 24)
            by = y + 56
            p.append(f'<rect x="{bx}" y="{by}" width="{bw}" height="96" rx="12" fill="#ffffff" stroke="{INK}" stroke-width="2"/>')
            lines = b.split("\n")
            for k, t in enumerate(lines):
                ty = by + 48 + (k - (len(lines) - 1) / 2) * 30
                p.append(f'<text x="{bx + bw / 2}" y="{ty}" text-anchor="middle" dominant-baseline="central" class="m">{t}</text>')
    # 外部寄信服務：接在業務規則層右側
    ey = top + 2 * (lh + gap)
    p.append(f'<rect x="{lx + lw + 70}" y="{ey + 40}" width="210" height="96" rx="12" fill="{FILL}" stroke="{INK}" stroke-width="2" stroke-dasharray="8 6"/>')
    p.append(f'<text x="{lx + lw + 175}" y="{ey + 73}" text-anchor="middle" dominant-baseline="central" class="m">外部寄信服務</text>')
    p.append(f'<text x="{lx + lw + 175}" y="{ey + 103}" text-anchor="middle" dominant-baseline="central" class="s">SMTP（驗證信）</text>')
    p.append(f'<line x1="{lx + lw + 10}" y1="{ey + 88}" x2="{lx + lw + 68}" y2="{ey + 88}" stroke="{INK}" stroke-width="2" marker-end="url(#open)"/>')
    H = top + len(layers) * (lh + gap) + 10
    return wrap(W, H, "分層架構圖（簡報版）", "\n".join(p))


def label(p, x, y, lines, anchor="middle", gap=30, cls="s"):
    for k, t in enumerate(lines):
        p.append(f'<text x="{x}" y="{y + k * gap}" text-anchor="{anchor}" class="{cls}">{t}</text>')


def arrow(p, pts, dash=False):
    d = " ".join(f"{x},{y}" for x, y in pts)
    extra = ' stroke-dasharray="10 7"' if dash else ""
    p.append(f'<polyline points="{d}" fill="none" stroke="{INK}" stroke-width="2.2"{extra} marker-end="url(#open)"/>')


def final_state(p, cx, cy):
    p.append(f'<circle cx="{cx}" cy="{cy}" r="17" fill="#ffffff" stroke="{INK}" stroke-width="2.5"/>')
    p.append(f'<circle cx="{cx}" cy="{cy}" r="10" fill="{INK}"/>')


def p08():
    """狀態機圖：依原圖 06，每條轉換寫成「事件 [守衛] / 動作」。"""
    W, H = 1900, 1060
    p = []
    sy = 430  # 起點與選擇節點的高度
    # 起點 → 選擇節點
    p.append(f'<circle cx="60" cy="{sy}" r="15" fill="{INK}"/>')
    cx = 600
    arrow(p, [(75, sy), (cx - 26, sy)])
    label(p, 330, sy - 125, ["學生新增並儲存", "[已登入 ∧ 必填齊全", "∧ 學期格式正確", "∧ 同課同學期無紀錄]", "/ 寫入紀錄"], gap=28)
    p.append(f'<polygon points="{cx},{sy - 26} {cx + 26},{sy} {cx},{sy + 26} {cx - 26},{sy}" fill="#ffffff" stroke="{INK}" stroke-width="2.5"/>')
    # 複合狀態
    gx0, gx1, gy0, gy1 = 840, 1320, 60, 800
    p.append(f'<rect x="{gx0}" y="{gy0}" width="{gx1 - gx0}" height="{gy1 - gy0}" rx="18" fill="#f5f8fc" stroke="{INK}" stroke-width="2.5"/>')
    p.append(f'<line x1="{gx0}" y1="{gy0 + 56}" x2="{gx1}" y2="{gy0 + 56}" stroke="{INK}" stroke-width="1.8"/>')
    p.append(f'<text x="{(gx0 + gx1) / 2}" y="{gy0 + 37}" text-anchor="middle" class="b">已儲存的修課紀錄</text>')
    states = [("修習中", "另列修習中，不採計已完成學分"), ("已通過", "送交採計規則判定"),
              ("未通過", "保留紀錄，不採計已完成學分"), ("尚未確認", "標示待確認，不採計已確認學分")]
    sx0, sx1, sh = gx0 + 36, gx1 - 36, 120
    for i, (name, desc) in enumerate(states):
        y = gy0 + 86 + i * 160
        my = y + sh / 2
        p.append(f'<rect x="{sx0}" y="{y}" width="{sx1 - sx0}" height="{sh}" rx="22" fill="{FILL}" stroke="{INK}" stroke-width="2.2"/>')
        p.append(f'<text x="{(sx0 + sx1) / 2}" y="{y + 46}" text-anchor="middle" class="b">{name}</text>')
        p.append(f'<line x1="{sx0}" y1="{y + 64}" x2="{sx1}" y2="{y + 64}" stroke="{INK}" stroke-width="1.2"/>')
        p.append(f'<text x="{(sx0 + sx1) / 2}" y="{y + 98}" text-anchor="middle" class="s">{desc}</text>')
        arrow(p, [(690, my), (sx0 - 2, my)])
        p.append(f'<text x="{(690 + sx0) / 2 + 6}" y="{my - 12}" text-anchor="middle" class="s">[{name}]</text>')
    first, last = gy0 + 86 + sh / 2, gy0 + 86 + 3 * 160 + sh / 2
    p.append(f'<line x1="{cx + 26}" y1="{sy}" x2="690" y2="{sy}" stroke="{INK}" stroke-width="2.2"/>')
    p.append(f'<line x1="690" y1="{first}" x2="690" y2="{last}" stroke="{INK}" stroke-width="2.2"/>')
    # 更正並儲存：複合狀態底部 → 選擇節點底部
    fy = 880
    arrow(p, [((gx0 + gx1) / 2, gy1), ((gx0 + gx1) / 2, fy), (cx, fy), (cx, sy + 28)])
    label(p, (cx + (gx0 + gx1) / 2) / 2 + 40, fy + 40, ["學生更正並儲存", "[紀錄屬於登入者 ∧ 更正後不重複]", "/ 更新學期、狀態與時間"], gap=30)
    # 兩條結束轉換
    fx = 1840
    for ty, lines in [(250, ["學生確認刪除", "[紀錄屬於登入者 ∧ 按「確認」]", "/ 刪除紀錄"]),
                      (520, ["帳號刪除", "[密碼正確 ∧ 已勾選無法復原]", "/ 同一交易串聯刪除"])]:
        arrow(p, [(gx1, ty), (fx - 19, ty)])
        label(p, (gx1 + fx) / 2, ty - 98, lines, gap=30)
        final_state(p, fx, ty)
    # 註解：守衛不成立
    nx0, ny0, nx1, ny1 = 1380, 640, 1870, 830
    p.append(f'<path d="M{nx0},{ny0} H{nx1 - 26} L{nx1},{ny0 + 26} V{ny1} H{nx0} Z" fill="#fdf1e3" stroke="{FOCUS_STROKE}" stroke-width="2"/>')
    label(p, nx0 + 20, ny0 + 38, ["守衛不成立時，轉換不發生：", "E1 重複、E2 必填未填：不建立", "非本人（QR-02）：回 403，不變", "E3 儲存失敗：整筆還原"], anchor="start", gap=38)
    p.append(f'<line x1="{nx0}" y1="{ny0 + 90}" x2="{gx1}" y2="{ny0 + 90}" stroke="{FOCUS_STROKE}" stroke-width="1.8" stroke-dasharray="4 6"/>')
    return wrap(W, H, "狀態機圖－修課紀錄（簡報版）", "\n".join(p))


def p12():
    """狀態機圖：依原圖 06-2，轉系（適用版本改變）後修課紀錄的採計方式。"""
    W, H = 1900, 1060
    p = [f'<defs><marker id="openf" viewBox="0 0 12 12" refX="11" refY="6" markerWidth="12" markerHeight="12" orient="auto">'
         f'<path d="M1,1 L11,6 L1,11" fill="none" stroke="{FOCUS_STROKE}" stroke-width="1.6"/></marker></defs>']
    def diamond(cx, cy):
        p.append(f'<polygon points="{cx},{cy - 26} {cx + 26},{cy} {cx},{cy + 26} {cx - 26},{cy}" fill="#ffffff" stroke="{INK}" stroke-width="2.5"/>')
    # 起點 → 選擇節點
    cx, cy = 380, 430
    p.append(f'<circle cx="{cx}" cy="70" r="15" fill="{INK}"/>')
    arrow(p, [(cx, 85), (cx, cy - 28)])
    label(p, cx - 16, 230, ["新增修課紀錄"], anchor="end")
    diamond(cx, cy)
    # 照原課程採計
    bx0, bx1, by0, by1 = 160, 500, 640, 760
    p.append(f'<rect x="{bx0}" y="{by0}" width="{bx1 - bx0}" height="{by1 - by0}" rx="22" fill="{FILL}" stroke="{INK}" stroke-width="2.2"/>')
    p.append(f'<text x="{(bx0 + bx1) / 2}" y="{by0 + 44}" text-anchor="middle" class="b">照原課程採計</text>')
    p.append(f'<line x1="{bx0}" y1="{by0 + 62}" x2="{bx1}" y2="{by0 + 62}" stroke="{INK}" stroke-width="1.2"/>')
    p.append(f'<text x="{(bx0 + bx1) / 2}" y="{by0 + 94}" text-anchor="middle" class="s">依新版本的類別採計</text>')
    arrow(p, [(cx, cy + 26), (cx, by0 - 2)])
    label(p, cx - 14, 560, ["[原課程在版本內]"], anchor="end")
    # 複合狀態：原課程不在適用版本內
    gx0, gx1, gy0, gy1 = 820, 1560, 60, 880
    p.append(f'<rect x="{gx0}" y="{gy0}" width="{gx1 - gx0}" height="{gy1 - gy0}" rx="18" fill="#f5f8fc" stroke="{INK}" stroke-width="2.5"/>')
    p.append(f'<line x1="{gx0}" y1="{gy0 + 56}" x2="{gx1}" y2="{gy0 + 56}" stroke="{INK}" stroke-width="1.8"/>')
    p.append(f'<text x="{(gx0 + gx1) / 2}" y="{gy0 + 37}" text-anchor="middle" class="b">原課程不在適用版本內</text>')
    states = [("未分類待確認", "不計入已確認學分", "[無抵免結果]"),
              ("抵免新系課程", "以抵免對象的課程與學分採計", "[抵免新系 ∧ 對象在版本內]"),
              ("抵免對象不在版本內", "同未分類待確認，可重新登錄", "[抵免新系 ∧ 對象在版本外]"),
              ("以他系選修承認", "原課程學分併入他系選修", "[以他系選修承認]"),
              ("不予抵免", "不計入畢業學分", "[不予抵免]")]
    sx0, sx1, sh, bus = gx0 + 36, gx1 - 36, 110, 510
    mids = []
    for i, (name, desc, guard) in enumerate(states):
        y = gy0 + 76 + i * 150
        my = y + sh / 2
        mids.append(my)
        p.append(f'<rect x="{sx0}" y="{y}" width="{sx1 - sx0}" height="{sh}" rx="22" fill="{FILL}" stroke="{INK}" stroke-width="2.2"/>')
        p.append(f'<text x="{(sx0 + sx1) / 2}" y="{y + 40}" text-anchor="middle" class="b">{name}</text>')
        p.append(f'<line x1="{sx0}" y1="{y + 58}" x2="{sx1}" y2="{y + 58}" stroke="{INK}" stroke-width="1.2"/>')
        p.append(f'<text x="{(sx0 + sx1) / 2}" y="{y + 90}" text-anchor="middle" class="s">{desc}</text>')
        arrow(p, [(bus, my), (sx0 - 2, my)])
        p.append(f'<text x="{(bus + gx0) / 2}" y="{my - 12}" text-anchor="middle" class="s">{guard}</text>')
    p.append(f'<line x1="{cx + 26}" y1="{cy}" x2="{bus}" y2="{cy}" stroke="{INK}" stroke-width="2.2"/>')
    p.append(f'<line x1="{bus}" y1="{mids[0]}" x2="{bus}" y2="{mids[-1]}" stroke="{INK}" stroke-width="2.2"/>')
    label(p, (cx + 26 + bus) / 2, cy - 14, ["[版本外]"])
    # 轉系（適用版本改變）：兩處都回到選擇節點重新判斷
    ty, lx = 960, 100
    p.append(f'<polyline points="{gx0 + 100},{gy1} {gx0 + 100},{ty} {lx},{ty} {lx},{cy} {cx - 28},{cy}" fill="none" stroke="{FOCUS_STROKE}" stroke-width="3.4" marker-end="url(#openf)"/>')
    p.append(f'<polyline points="{bx0},{(by0 + by1) / 2} {lx},{(by0 + by1) / 2}" fill="none" stroke="{FOCUS_STROKE}" stroke-width="3.4"/>')
    p.append(f'<circle cx="{lx}" cy="{(by0 + by1) / 2}" r="6" fill="{FOCUS_STROKE}"/>')
    p.append(f'<rect x="{300}" y="{ty - 62}" width="460" height="44" rx="8" fill="{FOCUS_FILL}" stroke="{FOCUS_STROKE}" stroke-width="1.6"/>')
    p.append(f'<text x="{530}" y="{ty - 32}" text-anchor="middle" class="m b">轉系或改入學年度（適用版本改變）</text>')
    # 學生登錄抵免結果 → 第二個選擇節點
    dx, dy = 1800, 566
    arrow(p, [(gx1, dy), (dx - 28, dy)])
    label(p, (gx1 + dx - 26) / 2, dy - 46, ["學生登錄", "抵免結果"], gap=26)
    diamond(dx, dy)
    arrow(p, [(dx, dy - 26), (dx, mids[1]), (sx1 + 2, mids[1])])
    p.append(f'<text x="{(gx1 + dx) / 2 - 10}" y="{mids[1] - 12}" text-anchor="middle" class="s">[對象在版本內]</text>')
    arrow(p, [(dx, dy + 26), (dx, mids[3]), (sx1 + 2, mids[3])])
    arrow(p, [(dx, mids[3]), (dx, mids[4]), (sx1 + 2, mids[4])])
    p.append(f'<text x="{(gx1 + dx) / 2 - 10}" y="{mids[3] - 12}" text-anchor="middle" class="s">[以他系選修承認]</text>')
    p.append(f'<text x="{(gx1 + dx) / 2 - 10}" y="{mids[4] - 12}" text-anchor="middle" class="s">[不予抵免]</text>')
    # 學生清除抵免結果 → 未分類待確認
    cl = 1650
    arrow(p, [(gx1, 252), (cl, 252), (cl, mids[0]), (sx1 + 2, mids[0])])
    label(p, cl + 16, mids[0] + 4, ["學生清除", "抵免結果"], anchor="start", gap=26)
    # 註解：守衛
    nx0, ny0, nx1, ny1 = 1000, 905, 1880, 1015
    p.append(f'<path d="M{nx0},{ny0} H{nx1 - 26} L{nx1},{ny0 + 26} V{ny1} H{nx0} Z" fill="#fdf1e3" stroke="{FOCUS_STROKE}" stroke-width="2"/>')
    label(p, nx0 + 20, ny0 + 38, ["登錄與清除的守衛：紀錄屬於登入者 ∧ 已通過；", "抵免對象 ∈ 目前適用版本（C13）。不成立 ⇒ 400／非本人 403，紀錄不變"], anchor="start", gap=40)
    return wrap(W, H, "狀態機圖－轉系與抵免（簡報版）", "\n".join(p))

def component(p, x0, y0, x1, y1, title, lines):
    p.append(f'<rect x="{x0}" y="{y0}" width="{x1 - x0}" height="{y1 - y0}" fill="{FILL}" stroke="{INK}" stroke-width="2.5"/>')
    ix, iy = x1 - 54, y0 + 16  # 元件圖示
    p.append(f'<rect x="{ix}" y="{iy}" width="34" height="42" fill="#ffffff" stroke="{INK}" stroke-width="2"/>')
    for ty in (iy + 9, iy + 25):
        p.append(f'<rect x="{ix - 9}" y="{ty}" width="18" height="9" fill="#ffffff" stroke="{INK}" stroke-width="2"/>')
    p.append(f'<text x="{x0 + 24}" y="{y0 + 40}" class="b">{title}</text>')
    label(p, x0 + 24, y0 + 82, lines, anchor="start", gap=32, cls="m")


def ball_socket_v(p, cx, top_y, bottom_y, name):
    """上方元件需要、下方元件提供的介面（球在下方元件、插座在上方元件）。"""
    cy = (top_y + bottom_y) / 2 + 8
    p.append(f'<line x1="{cx}" y1="{bottom_y}" x2="{cx}" y2="{cy + 16}" stroke="{INK}" stroke-width="2.2"/>')
    p.append(f'<circle cx="{cx}" cy="{cy}" r="16" fill="#ffffff" stroke="{INK}" stroke-width="2.2"/>')
    p.append(f'<line x1="{cx}" y1="{top_y}" x2="{cx}" y2="{cy - 26}" stroke="{INK}" stroke-width="2.2"/>')
    p.append(f'<path d="M{cx - 26},{cy} A26,26 0 0 1 {cx + 26},{cy}" fill="none" stroke="{INK}" stroke-width="2.2"/>')
    p.append(f'<text x="{cx + 46}" y="{cy + 8}" class="m">{name}</text>')


def p10():
    """元件圖：依功能切成元件（不是依層），呈現提供／需要的介面與元件間依賴。
    依據 Program.cs 相依注入與各控制器、服務的建構子：ProgressService 需要 CurriculumResolver、CommonService；
    EnrollmentService 需要 CurriculumResolver；AccountService 需要 IEmailSender（DevMailbox 或 SmtpEmailSender）。"""
    W, H = 2240, 1290
    p = []

    def socket_h(cx, cy, left_x, right_x, name):
        """左邊元件提供、右邊元件需要的水平介面。"""
        p.append(f'<line x1="{left_x}" y1="{cy}" x2="{cx - 16}" y2="{cy}" stroke="{INK}" stroke-width="2.2"/>')
        p.append(f'<circle cx="{cx}" cy="{cy}" r="16" fill="#ffffff" stroke="{INK}" stroke-width="2.2"/>')
        p.append(f'<line x1="{right_x}" y1="{cy}" x2="{cx + 26}" y2="{cy}" stroke="{INK}" stroke-width="2.2"/>')
        p.append(f'<path d="M{cx},{cy - 26} A26,26 0 0 1 {cx},{cy + 26}" fill="none" stroke="{INK}" stroke-width="2.2"/>')
        p.append(f'<text x="{cx}" y="{cy - 40}" text-anchor="middle" class="m">{name}</text>')

    # 瀏覽器
    env(p, 60, 20, 2180, 250, "«瀏覽器»")
    component(p, 100, 70, 1700, 220, "學生畫面（React）", ["修課紀錄、學分進度、全校共同、基本資料等頁面"])
    component(p, 1760, 70, 2140, 220, "預排課表", ["志願序、衝堂候補、學分提醒", "只存在瀏覽器，不送出選課"])

    # 伺服器
    env(p, 60, 300, 2180, 1270, "")
    p.append('<text x="2164" y="334" text-anchor="end" class="s">«App Service» 伺服器內的功能元件</text>')
    ty0, ty1 = 560, 740
    component(p, 100, ty0, 440, ty1, "帳號與寄信", ["註冊、驗證信、登入、", "基本資料、登記加修"])
    component(p, 520, ty0, 880, ty1, "修課紀錄", ["新增、更正、刪除、", "登錄抵免（C1 擋重複）"])
    component(p, 960, ty0, 1280, ty1, "全校共同", ["通識、體育、深耕、", "英文門檻"])
    # 進度判定（內含五個判定）
    px0, px1, py0, py1 = 1440, 2140, ty0, 820
    component(p, px0, py0, px1, py1, "進度判定", [])
    cw, ch, gx = 200, 70, 22
    cells = [("學分採計", False), ("必修與替代", False), ("畢業門檻", False), ("轉系抵免", False), ("加修", True)]
    for k, (name, focus) in enumerate(cells):
        r, c = divmod(k, 3)
        cx0 = px0 + 24 + c * (cw + gx)
        cy0 = py0 + 70 + r * (ch + 20)
        f, s = (FOCUS_FILL, FOCUS_STROKE) if focus else ("#ffffff", INK)
        p.append(f'<rect x="{cx0}" y="{cy0}" width="{cw}" height="{ch}" rx="8" fill="{f}" stroke="{s}" stroke-width="2"/>')
        p.append(f'<text x="{cx0 + cw / 2}" y="{cy0 + 44}" text-anchor="middle" class="m">{name}</text>')
    p.append(f'<text x="{px0 + 24 + 2 * (cw + gx)}" y="{py0 + 70 + ch + 20 + 44}" class="s" style="fill:{FOCUS_STROKE}">← 需求變動新增</text>')

    # 對前端提供的 REST 介面
    for cx, name in [(270, "/api/auth、/api/profile"), (700, "/api/enrollments"), (1120, "/api/common"), (1560, "/api/progress")]:
        ball_socket_v(p, cx, 220, ty0, name)

    # 進度判定需要全校共同的門檻結果
    socket_h(1360, 650, 1280, px0, "門檻結果")

    # 科目表版本對照：進度判定與修課紀錄都需要
    vx0, vx1, vy0, vy1 = 1440, 2140, 1000, 1150
    component(p, vx0, vy0, vx1, vy1, "科目表版本對照", ["依學系、學制、入學年度找適用版本", "（也提供 /api/curriculum）"])
    ball_socket_v(p, 1790, py1, vy0, "適用版本")
    arrow(p, [(700, ty1), (700, 1075), (vx0 - 2, 1075)], dash=True)
    p.append(f'<text x="730" y="1060" class="s">«use» 登錄抵免時檢查抵免對象在版本內（C13）</text>')

    # 寄信：IEmailSender 可抽換
    ball_socket_v(p, 270, ty1, 1000, "IEmailSender")
    component(p, 100, 1000, 600, 1150, "寄信實作（二選一）", ["開發信箱：未設定 Smtp:Host", "SMTP 寄信：正式環境"])

    p.append(f'<text x="100" y="1230" class="s">各元件都經 EF Core 讀寫 Azure SQL；科目表與共同規則由 JSON 種子資料匯入。預排課表的開課資料取自 /api/courses。</text>')
    return wrap(W, H, "元件圖（簡報版）", "\n".join(p))


def node3d(p, x0, y0, x1, y1, title, d=20):
    p.append(f'<polygon points="{x0},{y0} {x0 + d},{y0 - d} {x1 + d},{y0 - d} {x1},{y0}" fill="#c9dcef" stroke="{INK}" stroke-width="2.2"/>')
    p.append(f'<polygon points="{x1},{y0} {x1 + d},{y0 - d} {x1 + d},{y1 - d} {x1},{y1}" fill="#a9c8e6" stroke="{INK}" stroke-width="2.2"/>')
    p.append(f'<rect x="{x0}" y="{y0}" width="{x1 - x0}" height="{y1 - y0}" fill="{FILL}" stroke="{INK}" stroke-width="2.5"/>')
    p.append(f'<text x="{x0 + 20}" y="{y0 + 36}" class="b">{title}</text>')


def env(p, x0, y0, x1, y1, title):
    p.append(f'<rect x="{x0}" y="{y0}" width="{x1 - x0}" height="{y1 - y0}" fill="#ffffff" stroke="{INK}" stroke-width="2"/>')
    p.append(f'<text x="{x0 + 16}" y="{y0 + 32}" class="s">{title}</text>')


def artifact(p, x0, y0, x1, y1, lines):
    p.append(f'<rect x="{x0}" y="{y0}" width="{x1 - x0}" height="{y1 - y0}" fill="{FILL}" stroke="{INK}" stroke-width="2"/>')
    fx, fy = x1 - 34, y0 + 10  # 文件圖示
    p.append(f'<path d="M{fx},{fy} H{fx + 16} L{fx + 24},{fy + 8} V{fy + 30} H{fx} Z" fill="#ffffff" stroke="{INK}" stroke-width="1.6"/>')
    cy = (y0 + y1) / 2 - (len(lines) - 1) * 16 + 8
    label(p, (x0 + x1) / 2 - 10, cy, lines, gap=32, cls="m")


def link(p, pts, text=None, tx=0, ty=0, anchor="middle"):
    d = " ".join(f"{x},{y}" for x, y in pts)
    p.append(f'<polyline points="{d}" fill="none" stroke="{INK}" stroke-width="2.4"/>')
    if text:
        p.append(f'<text x="{tx}" y="{ty}" text-anchor="{anchor}" class="s">{text}</text>')


def p09():
    """部署圖：實際部署在 Azure（App Service＋Azure SQL Database），依 SAFinal 發佈設定檔 cgu-safinal - Web Deploy。"""
    W, H = 2410, 1030
    p = []
    # 學生端
    node3d(p, 30, 200, 460, 700, "«device» 學生電腦或手機")
    env(p, 55, 250, 435, 675, "«executionEnvironment» 網頁瀏覽器")
    artifact(p, 80, 300, 410, 420, ["«artifact» React 前端", "由 App Service 下載"])
    artifact(p, 80, 520, 410, 640, ["«artifact»", "本機儲存：預排課表"])
    # Azure 雲端
    p.append(f'<rect x="700" y="30" width="1260" height="970" rx="30" fill="#f7fafd" stroke="{INK}" stroke-width="2.4" stroke-dasharray="14 8"/>')
    p.append(f'<text x="730" y="72" class="b">«cloud» Microsoft Azure（日本東部，資源群組 rg-SAFinal）</text>')
    node3d(p, 740, 120, 1320, 960, "«device» App Service：cgu-safinal（Windows）")
    env(p, 770, 170, 1290, 930, "«executionEnvironment» IIS＋ASP.NET Core 8")
    artifact(p, 800, 230, 1260, 350, ["«artifact» wwwroot：React 建置檔", "index.html、assets"])
    artifact(p, 800, 390, 1260, 550, ["«artifact» SAFinal.Server.exe", "Web API、Identity、計算服務", "EF Core（自封式 win-x86）"])
    artifact(p, 800, 590, 1260, 710, ["«artifact» Data：種子 JSON", "courses-latest.json、科目表規則"])
    artifact(p, 800, 750, 1260, 870, ["«artifact» 應用程式設定", "連線字串、SMTP 帳密（不進版控）"])
    link(p, [(1030, 550), (1030, 590)])
    node3d(p, 1460, 330, 1920, 700, "«device» Azure SQL Database")
    env(p, 1480, 380, 1900, 675, "«executionEnvironment» SQL Database")
    artifact(p, 1520, 440, 1860, 620, ["«artifact» 專題資料庫", "帳號、規則、修課紀錄", "無伺服器：閒置自動暫停"])
    # 外部
    node3d(p, 2040, 850, 2380, 950, "«device» 寄信服務（SMTP）")
    node3d(p, 30, 800, 460, 990, "«device» 組員開發電腦")
    artifact(p, 60, 850, 430, 970, ["«artifact» Visual Studio", "發佈設定檔（Web Deploy）"])
    # 連線
    link(p, [(410, 360), (560, 360), (560, 290), (800, 290)])
    label(p, 492, 216, ["HTTPS 443", "azurewebsites.net", "頁面與 /api"], anchor="start", gap=28, cls="s")
    link(p, [(1260, 500), (1520, 500)])
    label(p, 1400, 455, ["TCP 1433", "（TLS）"], gap=28, cls="s")
    link(p, [(1260, 530), (1400, 530), (1400, 900), (2040, 900)], "SMTP over TLS（有設定 Smtp:Host 才寄）", 1420, 885, anchor="start")
    link(p, [(430, 915), (740, 915)])
    label(p, 585, 868, ["Web Deploy", "（HTTPS 443）"], gap=28, cls="s")
    return wrap(W, H, "部署圖（簡報版）", "\n".join(p))


if __name__ == "__main__":
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    for name, fn in [("P01_使用案例圖", p01), ("P01a_使用案例圖_原始版", p01_old), ("P01b_使用案例圖_變更後", p01_changed), ("P03_分層架構圖", p03), ("P04_類別圖_修課紀錄", p04), ("P08_狀態機圖_修課紀錄", p08), ("P09_部署圖", p09), ("P10_元件圖", p10), ("P12_狀態機圖_轉系抵免", p12)]:
        (OUT_DIR / f"{name}.svg").write_text(fn(), encoding="utf-8")
        print("saved", name)
