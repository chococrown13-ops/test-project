import sys
from datetime import date
from openpyxl import Workbook
from openpyxl.styles import Font, PatternFill, Alignment, Border, Side
from openpyxl.worksheet.datavalidation import DataValidation
from openpyxl.formatting.rule import DataBarRule, FormulaRule
from openpyxl.chart import BarChart, Reference
from openpyxl.comments import Comment

OUT = sys.argv[1]
FONT = "맑은 고딕"
N = 500  # 기록 줄 수

def f(size=10, bold=False, color="222222", italic=False):
    return Font(name=FONT, size=size, bold=bold, color=color, italic=italic)

INPUT = PatternFill("solid", fgColor="FFF6D5")   # 채우는 칸
HEAD = PatternFill("solid", fgColor="2F5D7C")
SOFT = PatternFill("solid", fgColor="EAF2F8")
EX = PatternFill("solid", fgColor="F2F2F2")
thin = Side(style="thin", color="C9D3DC")
BOX = Border(left=thin, right=thin, top=thin, bottom=thin)
CENTER = Alignment(horizontal="center", vertical="center")
LEFT = Alignment(horizontal="left", vertical="center", wrap_text=True)

def title(ws, text, sub):
    ws["A1"] = text
    ws["A1"].font = f(16, True, "2F5D7C")
    ws["A2"] = sub
    ws["A2"].font = f(9, color="707070")
    ws.row_dimensions[1].height = 28

def header(ws, row, labels, col=1):
    for i, t in enumerate(labels):
        c = ws.cell(row=row, column=col + i, value=t)
        c.font = f(10, True, "FFFFFF"); c.fill = HEAD; c.alignment = CENTER; c.border = BOX

def widths(ws, ws_w):
    for k, v in ws_w.items():
        ws.column_dimensions[k].width = v

def cell(ws, ref, value=None, fill=None, fmt=None, bold=False, align=None, color="222222"):
    c = ws[ref]
    if value is not None:
        c.value = value
    c.font = f(10, bold, color)
    c.border = BOX
    if fill: c.fill = fill
    if fmt: c.number_format = fmt
    c.alignment = align or CENTER
    return c

WON = '#,##0"원";-#,##0"원";"-"'
HRS = '0.0"시간";-0.0"시간";"-"'
PCT = '0%;-0%;"-"'
DATE = 'yyyy-mm-dd'

wb = Workbook()

# ---------------- 사용법 ----------------
ws = wb.active; ws.title = "사용법"
title(ws, "직장인 부업 기록표", "시간 · 수입 · 할 일을 한 파일에서")
rows = [
    ("3줄 사용법", None),
    ("1", "부업을 한 날, '시간 기록'에 날짜 · 부업 · 시간 · 한 일을 한 줄 적어요"),
    ("2", "돈이 들어오면 '수입'에 한 줄 적어요"),
    ("3", "'이번 주'에서 목표 대비 몇 % 했는지, '한 달 돌아보기'에서 시간당 수입을 봐요"),
    (None, None),
    ("칸 색", None),
    ("노란 칸", "직접 적는 칸"),
    ("흰 칸", "자동 계산 (고치지 않아요)"),
    ("회색 줄", "예시 줄 (보고 나서 지워요)"),
    (None, None),
    ("처음 한 번", None),
    ("설정", "주 목표 시간, 첫 수입 목표, 부업 이름과 비율을 내 것으로 바꿔요"),
]
r = 4
for a, b in rows:
    if a and b is None:
        ws.cell(row=r, column=1, value=a).font = f(11, True, "2F5D7C")
    elif a:
        ca = ws.cell(row=r, column=1, value=a); ca.font = f(10, True); ca.alignment = CENTER; ca.border = BOX
        cb = ws.cell(row=r, column=2, value=b); cb.font = f(10); cb.alignment = LEFT; cb.border = BOX
        if a == "노란 칸": ca.fill = INPUT
        if a == "회색 줄": ca.fill = EX
        if a == "흰 칸": ca.fill = PatternFill("solid", fgColor="FFFFFF")
    r += 1
widths(ws, {"A": 12, "B": 70})
ws.sheet_view.showGridLines = False

# ---------------- 설정 ----------------
st = wb.create_sheet("설정")
title(st, "설정", "처음 한 번 내 것으로 바꿔요")
cell(st, "A4", "주 목표 시간", SOFT, bold=True)
cell(st, "B4", 10, INPUT, '0"시간"')
cell(st, "C4", "최소 주 6~10시간", align=LEFT, color="707070")
cell(st, "A5", "첫 수입 목표", SOFT, bold=True)
cell(st, "B5", 10000, INPUT, WON)
cell(st, "C5", "첫 1만 원 벌기", align=LEFT, color="707070")
cell(st, "A6", "이번 주 월요일", SOFT, bold=True)
cell(st, "B6", "=TODAY()-WEEKDAY(TODAY(),2)+1", INPUT, DATE)
cell(st, "C6", "저절로 이번 주 · 다른 주를 보려면 날짜를 적어요", align=LEFT, color="707070")

header(st, 8, ["부업", "목표 비율", "메모"])
jobs = [("게임", 0.7, "마왕 출시"), ("템플릿", 0.2, "엑셀·노션 템플릿"), ("기록", 0.1, "AI로 게임 만들기 기록 글")]
for i in range(6):
    rr = 9 + i
    name, ratio, memo = jobs[i] if i < len(jobs) else (None, None, None)
    cell(st, f"A{rr}", name, INPUT)
    cell(st, f"B{rr}", ratio, INPUT, PCT)
    cell(st, f"C{rr}", memo, INPUT, align=LEFT)
cell(st, "A15", "합계", SOFT, bold=True)
cell(st, "B15", "=SUM(B9:B14)", SOFT, PCT, bold=True)
cell(st, "C15", '=IF(ROUND(B15,4)=1,"좋아요","합이 100%가 되게 맞춰요")', SOFT, align=LEFT)
widths(st, {"A": 16, "B": 14, "C": 42})
st.sheet_view.showGridLines = False
JOBS = "설정!$A$9:$A$14"

# ---------------- 시간 기록 ----------------
tl = wb.create_sheet("시간 기록")
title(tl, "시간 기록", "부업을 한 날 한 줄 · 하루에 여러 번 했으면 여러 줄")
header(tl, 4, ["날짜", "요일", "부업", "시간", "한 일"])
for rr in range(5, 5 + N):
    cell(tl, f"A{rr}", None, INPUT, DATE)
    cell(tl, f"B{rr}", f'=IF(A{rr}="","",CHOOSE(WEEKDAY(A{rr},2),"월","화","수","목","금","토","일"))')
    cell(tl, f"C{rr}", None, INPUT)
    cell(tl, f"D{rr}", None, INPUT, '0.0')
    cell(tl, f"E{rr}", None, INPUT, align=LEFT)
ex = date(2026, 12, 14)
tl["A5"] = ex; tl["C5"] = "게임"; tl["D5"] = 2; tl["E5"] = "예시 · 마왕 안드로이드 빌드 준비 (지워요)"
for c in "ABCDE":
    tl[f"{c}5"].fill = EX; tl[f"{c}5"].font = f(10, italic=True, color="707070")
dv = DataValidation(type="list", formula1=f"={JOBS}", allow_blank=True)
dv.error = "설정 시트의 부업 이름 중에서 골라요"; dv.errorTitle = "부업"
tl.add_data_validation(dv); dv.add(f"C5:C{4+N}")
dvt = DataValidation(type="decimal", operator="between", formula1="0", formula2="24", allow_blank=True)
dvt.error = "0~24 사이 시간 (30분은 0.5)"; tl.add_data_validation(dvt); dvt.add(f"D5:D{4+N}")
dvd = DataValidation(type="date", operator="greaterThan", formula1="36526", allow_blank=True)
dvd.error = "날짜로 적어요 (예: 2026-12-14)"; tl.add_data_validation(dvd); dvd.add(f"A5:A{4+N}")
tl["D4"].comment = Comment("30분은 0.5, 1시간 30분은 1.5", "기록표")
widths(tl, {"A": 13, "B": 7, "C": 12, "D": 9, "E": 52})
tl.freeze_panes = "A5"
TD, TJ, TH = f"'시간 기록'!$A$5:$A${4+N}", f"'시간 기록'!$C$5:$C${4+N}", f"'시간 기록'!$D$5:$D${4+N}"

# ---------------- 수입 ----------------
inc = wb.create_sheet("수입")
title(inc, "수입", "돈이 들어온 날 한 줄 · 수수료를 뺀 실제 받은 돈")
header(inc, 4, ["날짜", "부업", "판매처", "상품", "금액", "메모"])
for rr in range(5, 5 + N):
    cell(inc, f"A{rr}", None, INPUT, DATE)
    cell(inc, f"B{rr}", None, INPUT)
    cell(inc, f"C{rr}", None, INPUT)
    cell(inc, f"D{rr}", None, INPUT, align=LEFT)
    cell(inc, f"E{rr}", None, INPUT, '#,##0')
    cell(inc, f"F{rr}", None, INPUT, align=LEFT)
inc["A5"] = date(2026, 12, 28); inc["B5"] = "템플릿"; inc["C5"] = "크몽"; inc["D5"] = "부업 기록표"
inc["E5"] = 0; inc["F5"] = "예시 · 금액 0이라 합계에 안 들어가요 (지워요)"
for c in "ABCDEF":
    inc[f"{c}5"].fill = EX; inc[f"{c}5"].font = f(10, italic=True, color="707070")
dv2 = DataValidation(type="list", formula1=f"={JOBS}", allow_blank=True)
inc.add_data_validation(dv2); dv2.add(f"B5:B{4+N}")
dv3 = DataValidation(type="list", formula1='"크몽,포스타입,구글 플레이,블로그,기타"', allow_blank=True, showErrorMessage=False)
inc.add_data_validation(dv3); dv3.add(f"C5:C{4+N}")
inc["E4"].comment = Comment("수수료를 뺀, 실제로 받은 돈", "기록표")
# 옆 요약
header(inc, 4, ["요약", ""], col=8)
inc.merge_cells("H4:I4")
cell(inc, "H5", "지금까지 수입", SOFT, bold=True)
cell(inc, "I5", f"=SUM(E5:E{4+N})", fmt=WON, bold=True)
cell(inc, "H6", "첫 목표", SOFT, bold=True)
cell(inc, "I6", "=설정!B5", fmt=WON, color="008000")
cell(inc, "H7", "남은 금액", SOFT, bold=True)
cell(inc, "I7", "=MAX(0,I6-I5)", fmt=WON)
cell(inc, "H8", "달성", SOFT, bold=True)
cell(inc, "I8", '=IF(I5>=I6,"첫 목표 달성","아직")')
cell(inc, "H9", "진행", SOFT, bold=True)
cell(inc, "I9", "=IF(I6=0,0,MIN(1,I5/I6))", fmt=PCT)
inc.conditional_formatting.add("I9", DataBarRule(start_type="num", start_value=0, end_type="num", end_value=1, color="5DADE2"))
widths(inc, {"A": 13, "B": 11, "C": 13, "D": 22, "E": 11, "F": 40, "G": 3, "H": 15, "I": 15})
inc.freeze_panes = "A5"

# ---------------- 이번 주 ----------------
wk = wb.create_sheet("이번 주")
title(wk, "이번 주", "계획은 미리 적고, 실제 시간은 '시간 기록'에서 저절로")
cell(wk, "A4", "주 시작", SOFT, bold=True)
cell(wk, "B4", "=설정!B6", fmt=DATE, color="008000")
cell(wk, "C4", "목표 시간", SOFT, bold=True)
cell(wk, "D4", "=설정!B4", fmt=HRS, color="008000")
cell(wk, "E4", "실제 시간", SOFT, bold=True)
cell(wk, "F4", f'=SUMIFS({TH},{TD},">="&B4,{TD},"<="&B4+6)', fmt=HRS, bold=True)
cell(wk, "G4", "목표 대비", SOFT, bold=True)
cell(wk, "H4", "=IF(D4=0,0,F4/D4)", fmt=PCT, bold=True)
wk.conditional_formatting.add("H4", DataBarRule(start_type="num", start_value=0, end_type="num", end_value=1, color="5DADE2"))

header(wk, 6, ["요일", "날짜", "계획 부업", "할 일 (2시간 단위)", "완료", "실제 시간", "", ""])
days = ["월", "화", "수", "목", "금", "토", "일"]
for i, d in enumerate(days):
    rr = 7 + i
    cell(wk, f"A{rr}", d, SOFT, bold=True)
    cell(wk, f"B{rr}", f"=$B$4+{i}", fmt='mm-dd')
    cell(wk, f"C{rr}", None, INPUT)
    cell(wk, f"D{rr}", None, INPUT, align=LEFT)
    cell(wk, f"E{rr}", None, INPUT)
    cell(wk, f"F{rr}", f'=SUMIFS({TH},{TD},B{rr})', fmt=HRS)
dv4 = DataValidation(type="list", formula1=f"={JOBS}", allow_blank=True)
wk.add_data_validation(dv4); dv4.add("C7:C13")
dv5 = DataValidation(type="list", formula1='"✓"', allow_blank=True)
wk.add_data_validation(dv5); dv5.add("E7:E13")
wk.conditional_formatting.add("A7:F13", FormulaRule(formula=['$E7="✓"'], fill=PatternFill("solid", fgColor="E3F4E1")))
cell(wk, "A14", "합계", SOFT, bold=True)
for c in "BCDE":
    cell(wk, f"{c}14", None, SOFT)
cell(wk, "E14", '=COUNTIF(E7:E13,"✓")&"/"&COUNTA(D7:D13)', SOFT)
cell(wk, "F14", "=SUM(F7:F13)", SOFT, HRS, bold=True)
# 'header' wrote blanks into G6:H6; clear them
for c in "GH":
    wk[f"{c}6"].value = None; wk[f"{c}6"].fill = PatternFill(); wk[f"{c}6"].border = Border()

header(wk, 16, ["부업", "목표 비율", "목표 시간", "실제 시간", "실제 비율", "차이"])
for i in range(6):
    rr = 17 + i
    src = 9 + i
    cell(wk, f"A{rr}", f'=IF(설정!A{src}="","",설정!A{src})', color="008000")
    cell(wk, f"B{rr}", f'=IF(A{rr}="","",설정!B{src})', fmt=PCT, color="008000")
    cell(wk, f"C{rr}", f'=IF(A{rr}="","",$D$4*B{rr})', fmt=HRS)
    cell(wk, f"D{rr}", f'=IF(A{rr}="","",SUMIFS({TH},{TJ},A{rr},{TD},">="&$B$4,{TD},"<="&$B$4+6))', fmt=HRS)
    cell(wk, f"E{rr}", f'=IF(A{rr}="","",IF($F$4=0,0,D{rr}/$F$4))', fmt=PCT)
    cell(wk, f"F{rr}", f'=IF(A{rr}="","",D{rr}-C{rr})', fmt='+0.0"시간";-0.0"시간";"-"')
widths(wk, {"A": 10, "B": 12, "C": 12, "D": 40, "E": 10, "F": 12, "G": 11, "H": 11})
wk.sheet_view.showGridLines = False

# ---------------- 한 달 돌아보기 ----------------
mo = wb.create_sheet("한 달 돌아보기")
title(mo, "한 달 돌아보기", "숫자 3개만 보고, 다음 달에 바꿀 것 한 줄")
header(mo, 4, ["달", "총 시간", "수입", "시간당 수입", "다음 달에 바꿀 것"])
ID, IA = f"수입!$A$5:$A${4+N}", f"수입!$E$5:$E${4+N}"
for i in range(12):
    rr = 5 + i
    if i == 0:
        cell(mo, f"A{rr}", date(2026, 12, 1), INPUT, 'yyyy"년" m"월"')
    else:
        cell(mo, f"A{rr}", f"=EDATE(A{rr-1},1)", fmt='yyyy"년" m"월"')
    cell(mo, f"B{rr}", f'=SUMIFS({TH},{TD},">="&A{rr},{TD},"<"&EDATE(A{rr},1))', fmt=HRS)
    cell(mo, f"C{rr}", f'=SUMIFS({IA},{ID},">="&A{rr},{ID},"<"&EDATE(A{rr},1))', fmt=WON)
    cell(mo, f"D{rr}", f"=IF(B{rr}=0,0,C{rr}/B{rr})", fmt=WON)
    cell(mo, f"E{rr}", None, INPUT, align=LEFT)
cell(mo, "A17", "합계", SOFT, bold=True)
cell(mo, "B17", "=SUM(B5:B16)", SOFT, HRS, bold=True)
cell(mo, "C17", "=SUM(C5:C16)", SOFT, WON, bold=True)
cell(mo, "D17", "=IF(B17=0,0,C17/B17)", SOFT, WON, bold=True)
cell(mo, "E17", None, SOFT)
mo["A4"].comment = Comment("첫 달만 고치면 나머지는 저절로", "기록표")
widths(mo, {"A": 14, "B": 12, "C": 14, "D": 14, "E": 46})

ch = BarChart()
ch.type = "col"; ch.title = "달마다 수입"; ch.style = 10
ch.add_data(Reference(mo, min_col=3, min_row=4, max_row=16), titles_from_data=True)
ch.set_categories(Reference(mo, min_col=1, min_row=5, max_row=16))
ch.legend = None
ch.roundedCorners = False
ch.title.overlay = False
ch.x_axis.delete = False; ch.y_axis.delete = False
ch.y_axis.numFmt = '#,##0'
ch.height = 7.5; ch.width = 18
mo.add_chart(ch, "A19")
mo.sheet_view.showGridLines = False

# 시트 순서: 사용법, 이번 주, 시간 기록, 수입, 한 달 돌아보기, 설정
wb._sheets = [wb["사용법"], wb["이번 주"], wb["시간 기록"], wb["수입"], wb["한 달 돌아보기"], wb["설정"]]
wb.active = 0
wb.save(OUT)
print("saved", OUT)
