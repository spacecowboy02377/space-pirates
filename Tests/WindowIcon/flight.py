"""Check the actual Windows apphost as data, without starting the game or touching saves."""
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
from struct import unpack_from
import sys

ART = Path(__file__).resolve().parents[2] / 'Art/Insignia/SolarCutthroats.ico'
RT_ICON, RT_GROUP_ICON = 3, 14
LOAD_LIBRARY_AS_DATAFILE = 2
kernel = c.WinDLL('kernel32', use_last_error=True)
user = c.WinDLL('user32', use_last_error=True)
EnumName = c.WINFUNCTYPE(w.BOOL, w.HMODULE, c.c_void_p, c.c_void_p, w.LPARAM)


def api(dll, name, result, *args):
    func = getattr(dll, name)
    func.argtypes, func.restype = args, result
    return func


load = api(kernel, 'LoadLibraryExW', w.HMODULE, w.LPCWSTR, w.HANDLE, w.DWORD)
free = api(kernel, 'FreeLibrary', w.BOOL, w.HMODULE)
enumerate_names = api(kernel, 'EnumResourceNamesW', w.BOOL, w.HMODULE, c.c_void_p, EnumName, w.LPARAM)
find = api(kernel, 'FindResourceW', w.HRSRC, w.HMODULE, c.c_void_p, c.c_void_p)
size_of = api(kernel, 'SizeofResource', w.DWORD, w.HMODULE, w.HRSRC)
load_resource = api(kernel, 'LoadResource', w.HGLOBAL, w.HMODULE, w.HRSRC)
lock = api(kernel, 'LockResource', c.c_void_p, w.HGLOBAL)
extract = api(user, 'PrivateExtractIconsW', w.UINT, w.LPCWSTR, c.c_int, c.c_int, c.c_int,
              c.POINTER(w.HICON), c.POINTER(w.UINT), w.UINT, w.UINT)
destroy = api(user, 'DestroyIcon', w.BOOL, w.HICON)


def resource(module, kind, name):
    entry = find(module, name, kind)
    if not entry:
        raise c.WinError(c.get_last_error())
    ptr = lock(load_resource(module, entry))
    if not ptr:
        raise c.WinError(c.get_last_error())
    return c.string_at(ptr, size_of(module, entry))


def check(exe):
    ico = ART.read_bytes()
    count = unpack_from('<H', ico, 4)[0]
    module = load(str(exe), None, LOAD_LIBRARY_AS_DATAFILE)
    if not module:
        raise c.WinError(c.get_last_error())
    try:
        groups = []

        @EnumName
        def collect(_, kind, name, data):
            groups.append(name if name <= 0xffff else c.c_wchar_p(c.wstring_at(name)))
            return True

        if not enumerate_names(module, RT_GROUP_ICON, collect, 0):
            raise c.WinError(c.get_last_error())
        if len(groups) != 1:
            raise ValueError(f'Expected one unambiguous application icon, found {len(groups)}')
        group = resource(module, RT_GROUP_ICON, groups[0])
        if group[:6] != ico[:6] or len(group) != 6 + 14 * count:
            raise ValueError(f'Application icon: expected {count} The Last Tack frames, got {unpack_from("<H", group, 4)[0]}')
        sizes = []
        for i in range(count):
            src, dst = 6 + 16*i, 6 + 14*i
            n = ico[src] or 256
            length, offset = unpack_from('<II', ico, src + 8)
            icon_id = unpack_from('<H', group, dst + 12)[0]
            if group[dst:dst+12] != ico[src:src+12] or resource(module, RT_ICON, icon_id) != ico[offset:offset+length]:
                raise ValueError(f'{n}px resource {icon_id} differs from {ART.name}')
            icon, selected = w.HICON(), w.UINT()
            if extract(str(exe), 0, n, n, c.byref(icon), c.byref(selected), 1, 0) != 1 or not icon:
                raise ValueError(f'Windows could not extract the primary {n}px icon')
            destroy(icon)
            if selected.value != icon_id:
                raise ValueError(f'Windows selected {selected.value} rather than {icon_id} at {n}px')
            sizes.append(n)
        print(f'{exe.name}: group {groups[0]}, {count} byte-identical RT_ICON resources; Windows selected {sizes} px')
    finally:
        free(module)


if __name__ == '__main__':
    check(Path(sys.argv[1]).resolve(strict=True))
