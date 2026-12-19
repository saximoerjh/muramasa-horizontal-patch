"""Replay the game's 20x20 wait-icon update against the real x86 merge routine."""
import os
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parents[1]
source = (root / "src/scaling/build_ddraw.py").read_text(encoding="utf8")
merge = source[source.index("_MergeDirty:"):source.index("_PresentScaledFrame@8:")]
for offset, field in enumerate(("5DCAF4", "5DCAF8", "5DCAFC", "5DCB00")):
    merge = merge.replace("0x00" + field, "rect+" + str(offset * 4))

asm = """
.intel_syntax noprefix
.bss
_g_frame: .space 2359296
pixels: .space 2359296
.data
rect: .long 0,0,1024,576
.text
.global _start
_start:
    pushad
    cld
    lea edi, [pixels]
    mov ecx, 589824
    mov eax, 0x123456
    rep stosd
    lea esi, [pixels]
    call _MergeDirty

    lea edi, [pixels]
    mov ecx, 589824
    xor eax, eax
    rep stosd
    mov DWORD PTR [rect],884
    mov DWORD PTR [rect+4],554
    mov DWORD PTR [rect+8],904
    mov DWORD PTR [rect+12],573
    lea esi, [pixels]
    call _MergeDirty

    xor edx, edx
row:
    xor ecx, ecx
col:
    mov eax, 0x123456
    cmp edx,554
    jb check
    cmp edx,573
    ja check
    cmp ecx,884
    jb check
    cmp ecx,904
    jae check
    xor eax,eax
check:
    mov ebx, edx
    shl ebx,10
    add ebx,ecx
    cmp [_g_frame+ebx*4],eax
    jne fail
    inc ecx
    cmp ecx,1024
    jb col
    inc edx
    cmp edx,576
    jb row
    popad
    xor eax,eax
    ret
fail:
    popad
    mov eax,1
    ret
""" + merge

tools = Path(os.environ["MINGW_BIN"])
with tempfile.TemporaryDirectory() as work:
    path = Path(work)
    (path / "merge.s").write_text(asm, encoding="ascii")
    subprocess.run([tools / "as.exe", "--32", "merge.s", "-o", "merge.o"], cwd=path, check=True)
    subprocess.run([tools / "ld.exe", "-m", "i386pe", "-e", "_start", "merge.o", "-o", "merge.exe"], cwd=path, check=True)
    subprocess.run([path / "merge.exe"], check=True, timeout=5)
print("All 589824 pixels match the expected composite.")
