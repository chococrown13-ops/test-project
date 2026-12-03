"""Builds docs/setmoa/gemini-prompts.html (tap-to-copy prompt page for phones) from gemini-prompts.md.
python3 tools/setmoa-art/prompts_page.py"""
import re, json, pathlib
root = pathlib.Path(__file__).resolve().parents[2]
md = (root / "docs/setmoa/gemini-prompts.md").read_text()
common = re.search(r"## 2\..*?```\n(.*?)```", md, re.S).group(1).strip()
spirits = []
for block in re.split(r"\n### ", md.split("## 5.")[1].split("## 6.")[0])[1:]:
    head, *lines = block.split("\n")
    m = re.match(r"(.+?) \((.+?) · (.+?)\) `(\w+)`(.*)", head)
    names, el, role, sid, note = m.groups()
    stages = [re.search(r"`(.*)`", l).group(1) for l in lines if re.match(r"- ★[123] ", l)]
    spirits.append({"id": sid, "names": names.split(" → "), "el": el, "role": role, "magenta": "magenta" in note, "stages": stages})
fixes = [{"p": a.strip(), "t": b} for a, b in re.findall(r"^\| ([^|`]+?) \| `(.+?)` \|$", md.split("## 6.")[1], re.M)]
data = json.dumps({"common": common, "spirits": spirits, "fixes": fixes}, ensure_ascii=False)
tpl = (root / "tools/setmoa-art/prompts_page.tpl.html").read_text()
(root / "docs/setmoa/gemini-prompts.html").write_text(tpl.replace("/*DATA*/null", data))
print(len(spirits), "spirits", len(fixes), "fixes")
