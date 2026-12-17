"""게임 코드의 한국어 문구를 모아 영어 문구표(Assets/Resources/Lang/en.txt)를 갱신.

문구표 한 줄: 한국어<TAB>영어. 줄바꿈은 \\n으로 적음.
$"..." 보간 문자열은 {0}, {1} 자리로 바꿔 틀(템플릿)로 넣음. 게임은 화면에 그릴 때 (L.T)
먼저 그대로 찾고, 없으면 틀에 맞춰 보고, 자리에 들어간 말도 다시 찾아 바꿈.
이미 있는 번역은 지우지 않고 (코드에 없는 손으로 넣은 틀도 남음: 예 "{0}-{1} {2}" 스테이지 이름), 새 문구는 영어 칸을 비워 끝에 붙임.
실행: python3 Lang/extract.py  (unity/DemonKing에서)
"""
import re, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Game"
OUT = ROOT / "Assets" / "Resources" / "Lang" / "en.txt"
HANGUL = re.compile(r"[가-힣]")


def unescape(s):
    return s.replace("\\n", "\n").replace('\\"', '"').replace("\\\\", "\\").replace("\\t", "\t")


def esc(s):
    return s.replace("\\", "\\\\").replace("\n", "\\n").replace("\t", "\\t")


def strip_comments(code):
    out, i, n = [], 0, len(code)
    while i < n:
        c = code[i]
        if code.startswith("//", i):
            j = code.find("\n", i); i = n if j < 0 else j; continue
        if code.startswith("/*", i):
            j = code.find("*/", i); i = n if j < 0 else j + 2; continue
        if c == '"' or (c in "$@" and i + 1 < n and code[i + 1] in '"$@'):
            j = skip_string(code, i); out.append(code[i:j]); i = j; continue
        if c == "'":
            m = re.match(r"'(\\.|[^\\'])'", code[i:])
            if m: out.append(m.group(0)); i += len(m.group(0)); continue
        out.append(c); i += 1
    return "".join(out)


def skip_string(code, i):
    """i에서 시작하는 C# 문자열 끝 다음 위치."""
    pre = ""
    while code[i] in "$@":
        pre += code[i]; i += 1
    assert code[i] == '"'
    i += 1
    interp, verb = "$" in pre, "@" in pre
    while True:
        c = code[i]
        if verb and c == '"' and code[i + 1:i + 2] == '"': i += 2; continue
        if not verb and c == "\\": i += 2; continue
        if c == '"': return i + 1
        if interp and c == "{":
            if code[i + 1] == "{": i += 2; continue
            i = skip_hole(code, i + 1); continue
        i += 1


def skip_hole(code, i):
    depth = 0
    while True:
        c = code[i]
        if c == '"' or (c in "$@" and code[i + 1] in '"$@'):
            i = skip_string(code, i); continue
        if c == "'":
            m = re.match(r"'(\\.|[^\\'])'", code[i:]); i += len(m.group(0)); continue
        if c in "({[": depth += 1
        elif c in ")]": depth -= 1
        elif c == "}":
            if depth == 0: return i + 1
            depth -= 1
        i += 1


def literals(code):
    """(문구, 틀인지) 목록. 보간 안의 문자열도 따로 모음."""
    res, i, n = [], 0, len(code)
    while i < n:
        c = code[i]
        if c == '"' or (c in "$@" and i + 1 < n and code[i + 1] in '"$@'):
            j = skip_string(code, i)
            res.extend(parse_string(code[i:j]))
            i = j; continue
        i += 1
    return res


def parse_string(lit):
    pre = lit[:lit.index('"')]
    body = lit[len(pre) + 1:-1]
    interp, verb = "$" in pre, "@" in pre
    if not interp:
        s = body.replace('""', '"') if verb else unescape(body)
        return [(s, False)]
    out, inner, k, i = [], [], 0, 0
    while i < len(body):
        c = body[i]
        if c == "{" and body[i + 1:i + 2] == "{": out.append("{"); i += 2; continue
        if c == "}" and body[i + 1:i + 2] == "}": out.append("}"); i += 2; continue
        if c == "{":
            j = skip_hole(body + '"', i + 1)
            expr = body[i + 1:j - 1]
            inner.extend(literals(expr))
            out.append("{%d}" % k); k += 1; i = j; continue
        if not verb and c == "\\": out.append(body[i:i + 2]); i += 2; continue
        out.append(c); i += 1
    s = "".join(out)
    s = s.replace('""', '"') if verb else unescape(s)
    return [(s, k > 0)] + inner


def main():
    keys = []
    for f in sorted(SRC.rglob("*.cs")):
        if f.name == "Lang.cs": continue
        code = strip_comments(f.read_text(encoding="utf-8"))
        for s, _ in literals(code):
            if HANGUL.search(s) and s not in keys:
                keys.append(s)
    old = {}
    if OUT.exists():
        for line in OUT.read_text(encoding="utf-8").splitlines():
            if "\t" in line:
                ko, en = line.split("\t", 1); old[ko] = en
    OUT.parent.mkdir(parents=True, exist_ok=True)
    lines, seen = [], set()
    for ko in list(old) + keys:
        k = esc(ko) if ko in keys else ko
        if k in seen: continue
        seen.add(k)
        lines.append(f"{k}\t{old.get(k, '')}")
    OUT.write_text("\n".join(lines) + "\n", encoding="utf-8")
    empty = sum(1 for l in lines if l.endswith("\t"))
    unused = [k for k in old if k not in {esc(x) for x in keys}]
    print(f"문구 {len(keys)}개, 번역 안 된 것 {empty}개, 코드에서 사라진 것 {len(unused)}개")
    if "-v" in sys.argv:
        for u in unused: print("  사라짐:", u)


main()
