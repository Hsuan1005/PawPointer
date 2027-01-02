"""在 Windows 上做出 Mac 試作版：python pack.py
建置 → 檢查動作 → 做成 PawPointer.app → 簽章 → 核對 → 壓縮到 dist/。Apple 晶片和 Intel 各一份。

Mac 規定程式一定要有簽章才能執行。這裡用的是「臨時簽章」：只證明檔案沒有損壞，不需要 Apple 帳號；
所以朋友第一次打開仍要到「隱私權與安全性」允許。"""
import hashlib, os, plistlib, shutil, struct, subprocess, sys, zipfile
from concurrent.futures import ThreadPoolExecutor

sys.stdout.reconfigure(encoding='utf-8'); HERE = os.path.dirname(os.path.abspath(__file__)); os.chdir(HERE)
ID, VERSION, MIN = 'io.github.hsuan1005.pawpointer', '0.1.0', '11.0'
KINDS = {'osx-arm64': 'PawPointer-Mac-M系列.zip', 'osx-x64': 'PawPointer-Mac-Intel.zip'}
sha256 = lambda b: hashlib.sha256(b).digest()
up = lambda v, to: (v + to - 1) // to * to
PAGE = 4096


def commands(d):
    """列出執行檔(Mach-O 64 位元)的每個載入指令：種類、位置、長度"""
    magic, _, _, _, n, size = struct.unpack_from('<6I', d); assert magic == 0xFEEDFACF, '不是 64 位元的 Mac 程式'
    o = 32
    for _ in range(n):
        kind, l = struct.unpack_from('<2I', d, o); yield kind, o, l; o += l
    assert o == 32 + size


def segments(d): return {d[o + 8:o + 24].rstrip(b'\0').decode(): o for k, o, _ in commands(d) if k == 0x19}


def sign(d, info, resources):
    """在執行檔尾端加上簽章，內容是每 4096 個位元組的雜湊值，以及 Info.plist 和資源清單的雜湊值"""
    d = bytearray(d); assert not [1 for k, _, _ in commands(d) if k == 0x1D], '已經有簽章'
    seg = segments(d); text, link = seg['__TEXT'], seg['__LINKEDIT']
    n, size = struct.unpack_from('<2I', d, 16); at = 32 + size
    first = min(struct.unpack_from('<I', d, text + 72 + 80 * i + 48)[0] for i in range(struct.unpack_from('<I', d, text + 64)[0]))
    assert at + 16 <= first and not any(d[at:at + 16]), '沒有空間加入簽章指令'
    off, length = struct.unpack_from('<2Q', d, link + 40); assert off + length == len(d), '程式尾端有多餘的內容'
    d += bytes(up(len(d), 16) - len(d)); limit = len(d)

    need = struct.pack('>3I', 0xFADE0C01, 12, 0); cms = struct.pack('>2I', 0xFADE0B01, 8)
    special = [sha256(resources), sha256(need), sha256(info)]; pages = up(limit, PAGE) // PAGE; name = ID.encode() + b'\0'
    hashes = 88 + len(name) + 32 * len(special); cd = hashes + 32 * pages; total = 12 + 8 * 3 + cd + len(need) + len(cms); room = up(total, 16)
    struct.pack_into('<4I', d, at, 0x1D, 16, limit, room); struct.pack_into('<2I', d, 16, n + 1, size + 16)
    struct.pack_into('<Q', d, link + 32, up(limit + room - off, 0x4000)); struct.pack_into('<Q', d, link + 48, limit + room - off)

    exec_size = struct.unpack_from('<Q', d, text + 48)[0]
    head = struct.pack('>9I4B4I4Q', 0xFADE0C02, cd, 0x20400, 2, hashes, 88, len(special), pages, limit, 32, 2, 0, 12, 0, 0, 0, 0, 0, 0, exec_size, 1)
    assert len(head) == 88
    code = head + name + b''.join(special) + b''.join(sha256(d[i:min(i + PAGE, limit)]) for i in range(0, limit, PAGE))
    a = 12 + 8 * 3; index = struct.pack('>9I', 0xFADE0CC0, total, 3, 0, a, 2, a + cd, 0x10000, a + cd + len(need))
    return bytes(d + index + code + need + cms + bytes(room - total))


def verify(d, info=None, resources=None):
    """重新讀一次簽章，逐頁核對。也拿微軟簽好的檔案試過，確定讀法正確"""
    off, size = next(struct.unpack_from('<2I', d, o + 8) for k, o, _ in commands(d) if k == 0x1D); assert off + size == len(d)
    o = segments(d)['__LINKEDIT']; vm, at, length = struct.unpack_from('<3Q', d, o + 32); assert at + length == len(d) and vm >= length
    magic, _, count = struct.unpack_from('>3I', d, off); assert magic == 0xFADE0CC0
    good = 0
    for i in range(count):
        kind, p = struct.unpack_from('>2I', d, off + 12 + 8 * i); p += off
        if struct.unpack_from('>I', d, p)[0] != 0xFADE0C02: continue
        _, _, _, _, hashes, _, specials, pages, limit, width, algo, _, shift = struct.unpack_from('>9I4B', d, p)
        if algo != 2: continue
        assert limit == off and pages == up(limit, 1 << shift) >> shift
        for j in range(pages): assert d[p + hashes + 32 * j:p + hashes + 32 * j + 32] == sha256(d[j << shift:min(j + 1 << shift, limit)]), f'第 {j} 頁不符'
        slot = lambda k: d[p + hashes - 32 * k:p + hashes - 32 * k + 32]
        if info: assert specials >= 3 and slot(1) == sha256(info) and slot(3) == sha256(resources)
        good += 1
    assert good, '沒有 SHA-256 簽章'


def icon():
    """從 Windows 的圖示取出 PNG，包成 Mac 的格式"""
    d = open('../PawPointer/app.ico', 'rb').read(); parts = b''
    for i in range(struct.unpack_from('<H', d, 4)[0]):
        w, *_, size, at = struct.unpack_from('<4B2H2I', d, 6 + 16 * i); tag = {16: b'icp4', 32: b'icp5', 0: b'ic08'}.get(w)
        if tag: parts += tag + struct.pack('>I', size + 8) + d[at:at + size]
    return b'icns' + struct.pack('>I', len(parts) + 8) + parts


def sealed(files):
    """資源清單：app 裡每個檔案的雜湊值，少一個或改一個，Mac 都會說檔案已損毀"""
    return plistlib.dumps({
        'files': {k: hashlib.sha1(v).digest() for k, v in files.items()},
        'files2': {k: {'hash2': sha256(v)} for k, v in files.items()},
        'rules': {'^Resources/': True, '^Resources/.*\\.lproj/': {'optional': True, 'weight': 1000.0}, '^Resources/.*\\.lproj/locversion.plist$': {'omit': True, 'weight': 1100.0}, '^Resources/Base\\.lproj/': {'weight': 1010.0}, '^version.plist$': True},
        'rules2': {'.*\\.dSYM($|/)': {'weight': 11.0}, '^(.*/)?\\.DS_Store$': {'omit': True, 'weight': 2000.0}, '^(Frameworks|SharedFrameworks|PlugIns|Plug-ins|XPCServices|Helpers|MacOS|Library/(Automator|Spotlight|LoginItems))/': {'nested': True, 'weight': 10.0}, '^.*': True, '^Info\\.plist$': {'omit': True, 'weight': 20.0}, '^PkgInfo$': {'omit': True, 'weight': 20.0}, '^Resources/': {'weight': 20.0}, '^Resources/.*\\.lproj/': {'optional': True, 'weight': 1000.0}, '^Resources/.*\\.lproj/locversion.plist$': {'omit': True, 'weight': 1100.0}, '^Resources/Base\\.lproj/': {'weight': 1010.0}, '^[^/]+$': {'nested': True, 'weight': 10.0}, '^embedded\\.provisionprofile$': {'weight': 20.0}, '^version\\.plist$': {'weight': 20.0}}})


def run(*a):
    r = subprocess.run(a, capture_output=True, text=True, encoding='utf-8', errors='replace')
    if r.returncode: sys.exit(f'{" ".join(a)}\n{r.stdout}{r.stderr}')
    return r.stdout


def make(rid):
    out = f'obj/out-{rid}'; program = open(f'{out}/PawPointer', 'rb').read()
    home = os.path.expanduser(f'~/.nuget/packages/microsoft.netcore.app.runtime.{rid}'); pack = os.path.join(home, max(os.listdir(home), key=lambda v: [int(x) for x in v.split('.')]))
    verify(open(f'{pack}/runtimes/{rid}/native/libSystem.Native.dylib', 'rb').read()) # 微軟簽好的檔案，用來確定核對的方法沒有寫錯
    wolf = open('../PawPointer/animals/wolf.sprites', 'rb').read()
    files = {'Resources/AppIcon.icns': icon(), f'Resources/animals/wolf-{hashlib.sha256(wolf).hexdigest()[:8]}.sprites': wolf, 'Resources/dotnet-license.txt': open(f'{pack}/LICENSE.TXT', 'rb').read()}
    info = plistlib.dumps({'CFBundleIdentifier': ID, 'CFBundleName': 'PawPointer', 'CFBundleDisplayName': '爪爪鼠標', 'CFBundleExecutable': 'PawPointer', 'CFBundleIconFile': 'AppIcon', 'CFBundlePackageType': 'APPL', 'CFBundleInfoDictionaryVersion': '6.0', 'CFBundleShortVersionString': VERSION, 'CFBundleVersion': '1', 'LSMinimumSystemVersion': MIN, 'LSUIElement': True, 'NSHighResolutionCapable': True})
    resources = sealed(files); signed = sign(program, info, resources); verify(signed, info, resources)
    app = {'Info.plist': info, 'MacOS/PawPointer': signed, '_CodeSignature/CodeResources': resources, **files}

    os.makedirs('dist', exist_ok=True); to = f'dist/{KINDS[rid]}'
    with zipfile.ZipFile(to, 'w') as z:
        def put(name, data, mode, how): # 要記下「可以執行」，在 Windows 上壓縮時不會自動帶上
            i = zipfile.ZipInfo(name, (2027, 1, 2, 0, 0, 0)); i.create_system = 3; i.external_attr = mode << 16 | (0x10 if name.endswith('/') else 0); i.compress_type = how; z.writestr(i, data)
        for d in ('', 'PawPointer.app/', 'PawPointer.app/Contents/', *(f'PawPointer.app/Contents/{x}/' for x in ('MacOS', '_CodeSignature', 'Resources', 'Resources/animals'))): put('PawPointer/' + d, b'', 0o40755, zipfile.ZIP_STORED)
        for name, data in app.items(): put('PawPointer/PawPointer.app/Contents/' + name, data, 0o100755 if name.startswith('MacOS/') else 0o100644, zipfile.ZIP_STORED if name.endswith('.sprites') else zipfile.ZIP_DEFLATED)
        put('PawPointer/請先看我.txt', open('請先看我.txt', encoding='utf-8').read().encode('utf-8-sig'), 0o100644, zipfile.ZIP_DEFLATED)

    with zipfile.ZipFile(to) as z: # 從壓縮檔讀回來再核對一次
        base = 'PawPointer/PawPointer.app/Contents/'; read = lambda n: z.read(base + n); exe = z.getinfo(base + 'MacOS/PawPointer')
        assert exe.external_attr >> 16 == 0o100755; verify(read('MacOS/PawPointer'), read('Info.plist'), read('_CodeSignature/CodeResources'))
        seal = plistlib.loads(read('_CodeSignature/CodeResources'))['files2']; inside = {n[len(base):] for n in z.namelist() if n.startswith(base) and not n.endswith('/')}
        assert inside - {'Info.plist', 'MacOS/PawPointer', '_CodeSignature/CodeResources'} == set(seal) and all(sha256(read(k)) == v['hash2'] for k, v in seal.items())
    return f'{to}  {os.path.getsize(to) / 1048576:.1f} MB'


if __name__ == '__main__':
    run('dotnet', 'build', '-c', 'Release', '-v', 'q'); print(run('dotnet', 'bin/Release/net8.0/PawPointer.dll', '--check', 'obj/check.png'))
    for rid in KINDS: run('dotnet', 'publish', '-c', 'Release', '-r', rid, '-o', f'obj/out-{rid}', '-v', 'q') # 共用 obj，不能同時跑
    with ThreadPoolExecutor() as p:
        for line in p.map(make, KINDS): print('完成', line)
