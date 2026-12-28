"""Loads raw23_bridge.dll and checks its version and graceful failure paths.

Run on Windows:  python tools/raw23/smoke_test.py path\\to\\raw23_bridge.dll
"""
import ctypes
import sys

EXPECTED = b"0.23.0-Snapshot202611"


class Raw23Frame(ctypes.Structure):
    _fields_ = [
        ("width", ctypes.c_int), ("height", ctypes.c_int),
        ("left", ctypes.c_int), ("top", ctypes.c_int), ("flip", ctypes.c_int),
        ("crop_left", ctypes.c_int), ("crop_top", ctypes.c_int),
        ("crop_width", ctypes.c_int), ("crop_height", ctypes.c_int),
        ("cols", ctypes.c_int), ("rows", ctypes.c_int),
        ("gains", ctypes.c_float * 4),
        ("xyz", ctypes.c_float * 12),
    ]


def main() -> int:
    if len(sys.argv) != 2:
        print("usage: smoke_test.py <raw23_bridge.dll>")
        return 2
    dll = ctypes.CDLL(sys.argv[1])
    dll.raw23_version.restype = ctypes.c_char_p
    version = dll.raw23_version()
    print("version:", version.decode("ascii", "replace"))
    assert version == EXPECTED, f"unexpected version {version!r}"

    dll.raw23_open.restype = ctypes.c_void_p
    dll.raw23_open.argtypes = [ctypes.c_wchar_p, ctypes.c_int, ctypes.c_int, ctypes.POINTER(Raw23Frame)]
    dll.raw23_pixels.restype = ctypes.c_int
    dll.raw23_pixels.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_size_t]
    dll.raw23_close.restype = None
    dll.raw23_close.argtypes = [ctypes.c_void_p]

    frame = Raw23Frame()
    handle = dll.raw23_open("Z:\\definitely\\missing\\photo.ARW", 1, 1, ctypes.byref(frame))
    assert not handle, "opening a missing file must return null"
    handle = dll.raw23_open(None, 0, 1, ctypes.byref(frame))
    assert not handle, "null path must return null"
    dll.raw23_close(None)  # must be a harmless no-op
    print("load + version + graceful failure OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
