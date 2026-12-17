"""PixelLab으로 마왕 캐릭터 전체 그림 만들기 (서 있는 그림 → 공격·맞음 동작 → 게임 시트).

python roster.py still [id ...] [--force]   → out128/<id>_still_a·b.png (생성 2번, PL_RES=64면 예전)
python roster.py cands [id ...]             → out128/cands_<n>.png (지금·a·b 비교)
python roster.py pick guard=a mage=b ...     → 고른 후보를 <id>_still.png로
python roster.py anim  [id ...] [--force]   → out/<id>_attack.png, out/<id>_hurt.png (생성 2번)
python roster.py pack  [id ...]             → Assets/Resources/Art/units/<id>.png, <id>_gray.png
python roster.py sheet                      → compare_all.png (전체 미리보기)

시트: 66×78 칸 5개 (대기0, 대기1, 공격 준비, 공격, 맞음). 예전 44×52의 1.5배라 게임 코드는 칸 크기를 텍스처 너비로 셈.
모두 오른쪽을 봄 (적은 Unity에서 뒤집음). 화풍·색 참고는 각자의 원래 손 픽셀 그림 (원본 시트가 44×52일 때 만들어야 함).
"""
import os, sys, time
from concurrent.futures import ThreadPoolExecutor
from PIL import Image, ImageDraw, ImageFont, ImageOps
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen import call, b64, unb64, ref_frame, OUT, ROOT, UNITS
OUT64 = OUT
RES = int(os.environ.get('PL_RES', '128'))   # 그림 한 변 (128: 화면에 거의 1:1). 64는 예전 그림
if RES != 64: OUT = os.path.join(os.path.dirname(OUT64), f'out{RES}'); os.makedirs(OUT, exist_ok=True)

STYLE = ('cute chibi fantasy RPG character, big head, bright cheerful colors, full body standing, '
         'three-quarter view facing right with both eyes visible, clean pixel art, '
         'big expressive anime eyes with colored irises and white highlights')
NEG = 'pure side profile, only one eye visible, tiny black dot eyes, beady eyes, pill shaped black eyes, closed eyes, eyes without whites'
K = RES / 64
FW, FH, N = round(66 * K), round(78 * K), 5

M, R, MG, P, B = 'swinging weapon forward in a strong melee attack', 'shooting an arrow with a bow', \
    'casting a magic spell with glowing hands', 'raising staff and casting a glowing healing spell', 'lunging forward with a bite attack'

# id: (설명, 캔버스에서 차지하는 비율 %, 공격 동작)
ROSTER = {
    # 동료
    'guard': ('young human knight boy with big bright blue eyes standing, open-face steel helmet with small red plume, blue tabard, small round blue shield on his arm, short spear in his hand, no wings', 78, M),
    'dwarf': ('stout dwarf with big orange braided beard, brown leather armor, holding a steel war hammer', 74, M),
    'captain': ('full body standing female knight captain, long red hair, big green eyes, open-face steel helmet with red plume, steel breastplate, red cape, holding a flaming sword, legs and boots visible', 80, M),
    'mage': ('young girl mage with blue robe and wizard hat, holding a glowing orb staff', 80, MG),
    'imp': ('small mischievous green-skinned imp with tiny horns, dark hooded cloak, holding a dagger', 66, M),
    'sprite': ('small cheerful forest spirit girl with pale green skin, leaf crown with pink flowers, white leaf dress, tiny translucent wings', 70, P),
    'elf': ('blonde elf archer girl with pointed ears, green tunic, holding a wooden longbow', 80, R),
    'wolf': ('grey wolf beastman warrior standing upright, brown leather vest, holding a knife', 80, M),
    'bear': ('big friendly brown bear warrior standing upright, green vest, holding a wooden club', 86, M),
    'elder': ('elegant elf elder woman with long silver-white hair, light blue robe, holding an ice crystal staff', 82, MG),
    'bard': ('elf bard boy with teal feathered cap with pink feather, teal tunic, holding a lute', 80, P),
    'ghost': ('cute friendly white sheet ghost wearing a small steel helmet with red plume, holding a little wooden stick', 72, M),
    'cat': ('orange tabby cat beastman rogue standing upright, dark outfit with red scarf, holding twin claws daggers', 76, M),
    'angel': ('angel warrior girl with white wings, golden hair and small golden halo, white tunic, holding a golden lightning spear', 82, M),
    'veteran': ('old veteran soldier with grey beard and scar, steel armor with brown belt, holding a long sword', 82, M),
    'general': ('demon general with dark purple armor, curved horns, green skin, holding a purple shield and dark sword', 84, M),
    'skel': ('cute friendly skeleton archer with big round glowing blue eyes in the skull, small purple hood and scarf, bandage on the back, holding a bone longbow', 78, R),
    'baker': ('cheerful demon girl baker nun with two small red curved horns poking out of a short white veil, short purple hair, plum dress with white apron, small demon tail, holding a big round bread loaf', 80, P),
    'fox': ('small arctic fox beastman mage with fluffy white fur, big fluffy tail, light blue scarf and blue robe, holding a short icicle wand', 76, MG),
    'breeze': ('playful wind spirit child archer with soft short mint green hair tied with a leaf, pale skin, white and mint tunic with leaf cape, holding a wooden bow with a green feather arrow', 78, R),
    'pickpocket': ('cheerful elf girl thief with pointed ears, short navy hair with a star hairpin, dark blue hooded short cape with tiny stars, violet scarf, holding a small curved dagger', 78, M),
    'petal': ('gentle elf boy mage with pointed ears, soft pink hair, white and pink robe with flower petals, holding a wooden staff topped with a big blooming flower', 80, MG),
    'nurse': ('cute friendly little ghost girl nurse, pale translucent blue body with a wavy tail instead of legs, white nurse cap with a red cross, holding a big bandage roll', 72, P),
    'porter': ('demon boy with two clearly visible curved black horns growing from his head, short black hair, light purple skin, pointed ears, cheerful smile, brown work vest, big leather backpack, holding a wooden mallet', 80, M),
    'orchard': ('cheerful human farm girl archer with straw hat and long brown braid, green apron over a red checkered dress, holding a small wooden bow', 80, R),
    'squirrel': ('cute squirrel beastman archer with big fluffy orange tail, small acorn cap hat, green vest, holding a tiny wooden bow', 72, R),
    'astro': ('young demon boy astrologer with small curved horns, dark blue robe with golden star patterns, round glasses, holding a glowing star globe', 80, MG),
    'spring': ('gentle water spirit girl with flowing light blue water hair, translucent pale blue skin, white dress with water droplets, holding a small water jug', 76, P),
    'butler': ('friendly ghost butler with pale blue translucent body, neat black tailcoat and bow tie, monocle, holding a big ring of old keys', 76, M),
    'salamander': ('cute red panda beastman knight with fluffy striped tail, steel breastplate, small open helmet, red cape, round shield with a flame emblem, holding a short sword', 76, M),
    'snowpriest': ('gentle elf shrine maiden with long white hair and pointed ears, white and light blue robe with snowflake patterns, holding a wand with a snowflake crystal', 80, P),
    'lantern': ('quiet undead lantern keeper girl, pale skin, short dark purple hair, black hooded cloak, holding a glowing purple lantern, friendly smile', 80, MG),
    'courier': ('energetic young human courier boy with yellow scarf, blue messenger cap, leather bag full of letters, holding a short spear crackling with small lightning', 80, M),
    'cartographer': ('young demon girl archer with small horns, short teal hair, dark violet coat with star map patterns, rolled map on her back, holding a crystal bow', 80, R),
    'dew': ('cute small water droplet spirit girl, light aqua translucent skin, short wavy hair like a water drop, leaf green scarf, big bright eyes, holding a small grass blade dagger', 76, M),
    'armor': ('friendly living suit of armor, chunky round knight helmet with a short blue plume and no horns, open visor showing a dark empty inside with two large clearly visible glowing light blue eyes, sturdy silver plate armor with a faded blue tabard and small rust spots, holding a longsword', 80, M),
    'mossrock': ('cute round moss covered stone golem spirit, mossy green back with tiny flowers, a little bird nest on its head, two big round gentle eyes, stubby stone arms', 78, M),
    'acrobat': ('cheerful young human acrobat girl, circus outfit in red and white stripes, ribbons, small bells on ankles, ponytail, holding two ribbon daggers', 80, M),
    'hedgehog': ('cute hedgehog beastman healer, brown spines with herb sprigs tucked in, round glasses, green apron with pockets of herbs, holding a small wooden staff with a mint leaf', 76, P),
    'moonhunter': ('calm elf huntress with long silver blue hair in a braid and pointed ears, dark green hooded cloak with crescent moon clasp, owl feather in hair, holding a curved moon shaped bow', 80, R),
    'librarian': ('sleepy friendly undead librarian boy, pale grey skin, messy ash hair, round glasses, long navy scholar robe with many book straps, holding a thick old glowing book', 80, MG),
    'candy': ('cheerful little demon witch girl with small curved horns, pink twin tails, pastel pink and mint dress with candy stripes, cotton candy cloud floating beside her, holding a big lollipop staff', 78, MG),
    'firework': ('cheerful demon boy with small horns, spiky orange hair, two big bright eyes clearly visible, round goggles pushed up on top of his head, red festival coat with star patterns, smiling, holding a small crossbow with a firework rocket', 80, R),
    'badger': ('cute chubby honey badger animal warrior, round badger face with small round ears and short snout, black fur with a wide white stripe from forehead down the back, two friendly eyes, brown headband, leather vest, holding a small pickaxe', 80, M),
    'glacier': ('calm elf knight girl with long pale blue hair and pointed ears, light silver armor with ice crystal shoulder plates, white cape, holding a large round ice shield and a frost hammer', 80, M),
    'chime': ('kind young human priest boy with short brown hair, white and sky blue priest robe with wind swirl patterns, feather ribbons, holding a staff topped with a silver bell', 80, P),
    'nebula': ('full body small star spirit girl standing, short wavy indigo hair with tiny star sparkles, light violet starry dress with long sleeves, small feet visible, two bright friendly eyes, holding a glowing star orb in one hand', 78, MG),
    'flamedancer': ('graceful elf sword dancer with red braided hair and pointed ears, modest long sleeved orange and gold dancer robe with silk sashes covering the body, loose trousers, holding two curved swords with small flames, cheerful smile', 80, M),
    'moonshade': ('kind cheerful undead shrine maiden girl with pale lavender skin, long dark purple hair with a crescent moon hairpin, white and lilac robe with silver moon patterns, warm smile, two visible eyes, holding a small crescent moon bell staff', 80, P),
    'watcher': ('small cute guardian angel child with blonde hair, golden halo, big white wings, white robe', 74, P),
    # 적
    'slime': ('round blue-teal jelly slime monster with cute eyes', 50, 'bouncing forward to body slam'),
    'archer': ('goblin archer with green skin and brown leather cap, brown tunic, holding a short bow', 74, R),
    'bones': ('skeleton knight with skull head, dark iron armor, holding a rusty spear', 80, M),
    'thorn': ('small walking thorny vine bush monster with red eyes and brown thorns', 60, 'lashing forward with thorny vines'),
    'frostwolf': ('icy white-blue frost wolf with ice spikes on its back, on four legs', 66, B),
    'wisp': ('small floating will-o-wisp: a ghostly pale blue flame with a cute face, big eyes and smile, flickering fire tail, tiny ice sparkles around, not a crystal', 54, MG),
    'bandit': ('human bandit with red bandana, brown leather clothes, holding a curved sword', 80, M),
    'crossbow': ('bandit crossbowman with brown hood and brown tunic, holding a crossbow', 80, 'aiming and firing a crossbow'),
    'remnant': ('goblin demon army soldier with brown helmet, dark armor, holding a spear', 80, M),
    'shade': ('purple shadow bat with glowing red eyes, wings spread', 58, B),
    'cloudsprite': ('small fluffy white cloud spirit with cute sleepy face', 54, MG),
    'harpy': ('storm harpy with blue-grey feathered wings for arms, yellow talons, blue hood', 80, 'swooping forward with a talon strike'),
    'angelguard': ('tall temple guardian angel knight standing, small white wings on back, silver helmet, white plate armor, golden cross shield and golden staff', 86, M),
    'angelarcher': ('temple angel archer with white wings and silver hair, white robe, holding a golden bow', 80, R),
    'sword': ('young knight girl who is a personified holy sword, short silver hair with a blue streak, glowing blue eyes, white and silver armor with a blue cape, holding a shining holy sword', 82, M),
    'voidling': ('small floating blob of void with a cute grumpy face, pastel violet and black starry body, tiny wisps', 56, B),
    'riftmage': ('mysterious rift mage in a pale lavender hooded robe with star patterns, glowing violet eyes, holding a crystal orb', 80, MG),
    'edgeknight': ('pale knight from the edge of the world, cracked white armor with violet glow in the cracks, holding a round shield and sword', 82, M),
    # 큰 적·보스
    'riftbeast': ('huge rift beast like a big wolf made of starry violet void, glowing eyes, crystals on its back', 96, B),
    'bosswarden': ('tall rift warden boss, a faceless guardian in white and violet armor with a halo of floating stone shards, holding a long spear', 94, M),
    'bosssword': ('possessed hero sword spirit boss, a silver-haired knight girl wreathed in violet void flames, glowing violet eyes, cracked silver armor, holding a huge glowing sword', 94, M),
    'golem': ('huge brown rock golem with glowing orange lava cracks', 96, 'smashing forward with a heavy stone fist'),
    'ogre': ('huge green ogre with big belly, brown loincloth, holding a big wooden club', 96, M),
    'stormgolem': ('huge blue stone golem crackling with yellow lightning', 96, 'smashing forward with a heavy stone fist'),
    'darkknight': ('tall shadow knight in black armor with purple glowing eyes, holding a purple greatsword', 92, M),
    'bosscaptain': ('possessed red-haired female guard captain boss wearing a steel knight helmet, steel breastplate, burning red cape, flaming sword, glowing eyes, fire aura', 92, M),
    'bosselder': ('possessed elf elder boss covered in frost, icy white hair, dark blue robe, ice crystal staff', 92, MG),
    'bossbandit': ('bandit chief boss with eyepatch, red bandana, brown coat, twin curved swords', 92, M),
    'bossgeneral': ('possessed demon general boss with black horned armor and purple shadow flames, purple shield', 94, M),
    'bossharpy': ('storm harpy queen boss with large blue wings, golden crown, yellow talons', 94, 'swooping forward with a talon strike'),
    'bossangel': ('possessed archangel woman boss with uncovered face, no helmet, long silver hair, glowing golden eyes, golden circlet, large storm blue wings, dark blue armor, golden spear', 94, M),
}
HURT = 'getting hit and recoiling backward in pain'
BIG = 'big exaggerated clearly visible motion: '   # 서 있는 그림과 차이가 작게 나온 공격에 붙임


def still(uid, force=False):
    """서 있는 그림 후보 둘 (_a, _b). 고른 것을 <id>_still.png로 복사 (pick)."""
    done = []
    for tag in 'ab':
        p = os.path.join(OUT, f'{uid}_still_{tag}.png')
        if os.path.exists(p) and not force: continue
        desc, cov, _ = ROSTER[uid]
        body = {'description': f'{desc}, {STYLE}', 'image_size': {'width': RES, 'height': RES}, 'no_background': True,
                'view': 'side', 'direction': 'south-east', 'outline': 'single color outline', 'shading': 'detailed shading' if RES > 64 else 'medium shading',
                'detail': 'highly detailed' if RES > 64 else 'medium detail', 'coverage_percentage': cov, 'text_guidance_scale': 8,
                'negative_description': NEG, 'seed': 11 if tag == 'a' else 29}
        # 화풍·색 참고: 지금(64) 그림을 키워서 (디자인이 크게 바뀌지 않게)
        old = os.path.join(OUT64, f'{uid}_still.png')
        if RES != 64 and os.path.exists(old): body['style_image'] = b64(Image.open(old).convert('RGBA').resize((RES, RES), Image.NEAREST)); body['style_strength'] = 30
        else:
            ref = ref_frame(uid, RES)
            if ref is not None: body['style_image'] = b64(ref); body['style_strength'] = 25
        r = call('POST', '/v2/create-image-bitforge', body)
        unb64(r['image']).save(p); done.append(tag)
    return f'{uid}: 후보 {"".join(done) or "있음"}'


def pick(uid, tag):
    import shutil; shutil.copy(os.path.join(OUT, f'{uid}_still_{tag}.png'), os.path.join(OUT, f'{uid}_still.png'))


def animate(uid, action, name, force=False):
    p = os.path.join(OUT, f'{uid}_{name}.png')
    if os.path.exists(p) and not force: return
    first = Image.open(os.path.join(OUT, f'{uid}_still.png')).convert('RGBA')
    r = call('POST', '/v2/animate-with-text-v3', {'first_frame': b64(first), 'action': action, 'frame_count': 4, 'no_background': True})
    job = r['background_job_id']
    for _ in range(150):
        time.sleep(4)
        j = call('GET', f'/v2/background-jobs/{job}')
        if j.get('status') == 'completed': break
        if j.get('status') == 'failed': raise RuntimeError(f'{uid} {name} 실패')
    else: raise RuntimeError(f'{uid} {name} 시간 초과')
    imgs = [unb64(i) for i in j['last_response']['images']]
    sh = Image.new('RGBA', (RES * len(imgs), RES), (0, 0, 0, 0))
    for i, im in enumerate(imgs): sh.paste(im.resize((RES, RES), Image.NEAREST) if im.size != (RES, RES) else im, (i * RES, 0))
    sh.save(p)


def anim(uid, force=False):
    animate(uid, ROSTER[uid][2], 'attack', force); animate(uid, HURT, 'hurt', force)
    return f'{uid}: 동작'


def clean(im):
    """반투명 가장자리 정리: 알파를 0/255로."""
    a = im.getchannel('A').point(lambda v: 255 if v >= 128 else 0)
    im = im.copy(); im.putalpha(a); return im


def diff(a, b):
    from PIL import ImageChops
    return sum(ImageChops.difference(a.convert('RGBA'), clean(b)).convert('L').point(lambda v: 1 if v > 40 else 0).getdata())


def frames_of(path):
    sh = Image.open(path).convert('RGBA')
    return [sh.crop((i * RES, 0, i * RES + RES, RES)) for i in range(sh.width // RES)]


def pack(uid):
    st = clean(Image.open(os.path.join(OUT, f'{uid}_still.png')).convert('RGBA'))
    atk = frames_of(os.path.join(OUT, f'{uid}_attack.png')); hurt = frames_of(os.path.join(OUT, f'{uid}_hurt.png'))
    # 대기1: 윗몸을 1px 내린 숨쉬기
    bb = st.getbbox() or (0, 0, RES, RES); mid = (bb[1] + bb[3]) // 2; px = max(1, RES // 64)
    idle1 = Image.new('RGBA', (RES, RES), (0, 0, 0, 0))
    idle1.paste(st.crop((0, mid, RES, RES)), (0, mid)); idle1.paste(st.crop((0, 0, RES, mid)), (0, px))
    # 동작마다 서 있는 그림과 가장 많이 달라진 칸을 고름 (공격 준비는 그 앞 칸)
    k = max(range(2, len(atk)), key=lambda i: diff(st, atk[i]))
    h = max(range(1, len(hurt)), key=lambda i: diff(st, hurt[i]))
    seq = [st, idle1, clean(atk[k - 1]), clean(atk[k]), clean(hurt[h])]
    # AI 동작이 작게 나온 캐릭터: 공격 준비는 뒤로 2px, 공격은 앞으로 4px, 맞음은 뒤로 2px (모두 오른쪽을 봄)
    area = sum(1 for p in st.getchannel('A').getdata() if p)
    if diff(st, atk[k]) < 0.5 * area:
        for j, dx in ((2, -2), (3, 4), (4, -2)):
            g = Image.new('RGBA', (RES, RES), (0, 0, 0, 0)); g.paste(seq[j], (dx * px, 0), seq[j]); seq[j] = g
    dy = RES - 1 - bb[3] + 1   # 서 있는 그림의 발을 칸 바닥에
    sheet = Image.new('RGBA', (FW * N, FH), (0, 0, 0, 0))
    for i, f in enumerate(seq):
        sheet.paste(f, (i * FW + round(K), FH - RES + dy), f)
    sheet.save(os.path.join(UNITS, f'{uid}.png'))
    g = sheet.convert('LA').convert('RGBA'); g.save(os.path.join(UNITS, f'{uid}_gray.png'))
    readable(uid); readable(uid + '_gray')
    return f'{uid}: 시트'


def readable(name):
    """얼굴 영역을 그림에서 찾으려고 읽기 가능으로."""
    m = os.path.join(UNITS, name + '.png.meta')
    if os.path.exists(m):
        s = open(m).read()
        if 'isReadable: 0' in s: open(m, 'w').write(s.replace('isReadable: 0', 'isReadable: 1'))


def sheet():
    f = ImageFont.truetype(os.environ.get('KFONT', '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'), 16)
    ids = [i for i in ROSTER if os.path.exists(os.path.join(UNITS, i + '.png'))]
    S = 2; cw = FW * N * S + 20; ch = FH * S + 26; cols = 2
    c = Image.new('RGBA', (cols * cw, ((len(ids) + cols - 1) // cols) * ch), (226, 236, 214, 255)); d = ImageDraw.Draw(c)
    for k, i in enumerate(ids):
        sh = Image.open(os.path.join(UNITS, i + '.png')).convert('RGBA')
        if sh.width != FW * N: continue
        x = (k % cols) * cw + 10; y = (k // cols) * ch
        d.text((x, y + 2), i, fill=(30, 30, 30), font=f)
        c.alpha_composite(sh.resize((sh.width * S, sh.height * S), Image.NEAREST), (x, y + 22))
    c.save(os.path.join(os.path.dirname(OUT), 'compare_all.png')); print('compare_all.png', c.size)


def cands(ids):
    """후보 비교: 줄마다 지금 그림 · 후보 a · 후보 b (고르기용) → out<RES>/cands_<n>.png"""
    D = 192; f = ImageFont.load_default(size=22)
    for n in range(0, len(ids), 8):
        part = ids[n:n + 8]
        c = Image.new('RGBA', (60 + 3 * (D + 10) + 130, len(part) * (D + 10) + 10), (238, 232, 214, 255)); d = ImageDraw.Draw(c)
        for r, u in enumerate(part):
            d.text((6, r * (D + 10) + 10), u, fill=(40, 30, 20), font=f)
            for k, p in enumerate([os.path.join(OUT64, f'{u}_still.png'), os.path.join(OUT, f'{u}_still_a.png'), os.path.join(OUT, f'{u}_still_b.png')]):
                if not os.path.exists(p): continue
                c.alpha_composite(Image.open(p).convert('RGBA').resize((D, D), Image.NEAREST), (130 + k * (D + 10), 10 + r * (D + 10)))
        c.save(os.path.join(OUT, f'cands_{n // 8}.png'))


if __name__ == '__main__':
    a = sys.argv[1:]; force = '--force' in a; a = [x for x in a if x != '--force']
    cmd, ids = a[0], (a[1:] or list(ROSTER))
    if cmd == 'sheet': sheet(); sys.exit()
    if cmd == 'cands': cands(ids); sys.exit()
    if cmd == 'pick': [pick(*x.split('=')) for x in ids]; sys.exit()   # pick guard=a mage=b ...
    fn = {'still': still, 'anim': anim, 'pack': pack}[cmd]
    def run(i):
        try: return fn(i, force) if cmd != 'pack' else fn(i)
        except SystemExit as e: return f'{i}: 오류 {e}'
        except Exception as e: return f'{i}: 오류 {e}'
    with ThreadPoolExecutor(4 if cmd != 'pack' else 1) as ex:
        for msg in ex.map(run, ids): print(msg, flush=True)
