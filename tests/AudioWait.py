"""Execute the x86 audio wait routine with deterministic Win32 test doubles."""
import os
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parents[1]
source = (root / "src/scaling/build_ddraw.py").read_text(encoding="utf8")
routine = source[source.index("_SafeWaitAudioThread@4:"):source.index("_Hook_StopAudioWait:")]
asm = """
.intel_syntax noprefix
.data
audio: .space 0x170
signals: .long 0
waits: .long 0
logs: .long 0
last: .long 0
remaining: .long 0
result: .long 0
.text
.global _start
_start:
    pushad
    # timeouts, final result, expected failure, signal count, logs, last event
    .macro check delays, status, error, count, events, code
        mov DWORD PTR [signals], 0
        mov DWORD PTR [waits], 0
        mov DWORD PTR [logs], 0
        mov DWORD PTR [last], 0
        mov DWORD PTR [remaining], \\delays
        mov DWORD PTR [result], \\status
        lea eax, [audio]
        push eax
        call _SafeWaitAudioThread@4
        cmp eax, \\error
        jne fail
        cmp DWORD PTR [signals], \\count
        jne fail
        cmp DWORD PTR [waits], \\count
        jne fail
        cmp DWORD PTR [logs], \\events
        jne fail
        cmp DWORD PTR [last], \\code
        jne fail
    .endm
    check 0,0,0,0,0,0
    mov DWORD PTR [audio+0x15c], 123
    mov DWORD PTR [audio+0x16c], 456
    check 0,0,0,1,0,0
    check 3,0,0,4,1,4
    check 25,0,1,25,2,5
    check 0,-1,1,1,1,6
    popad
    xor eax,eax
    ret
fail:
    popad
    mov eax,1
    ret
_SetEvent@4:
    cmp DWORD PTR [esp+4],456
    jne bad
    inc DWORD PTR [signals]
    mov eax,1
    ret 4
_WaitForSingleObject@8:
    cmp DWORD PTR [esp+4],123
    jne bad
    cmp DWORD PTR [esp+8],200
    jne bad
    inc DWORD PTR [waits]
    mov eax,[signals]
    cmp eax,[waits]
    jne bad
    mov eax,[result]
    dec DWORD PTR [remaining]
    js ready
    mov eax,0x102
ready:
    ret 8
bad:
    int 3
_LogDiag@8:
    inc DWORD PTR [logs]
    mov eax,[esp+4]
    mov [last],eax
    ret 8
""" + routine

tools = Path(os.environ["MINGW_BIN"])
with tempfile.TemporaryDirectory() as work:
    path = Path(work)
    (path / "audio.s").write_text(asm, encoding="ascii")
    subprocess.run([tools / "as.exe", "--32", "audio.s", "-o", "audio.o"], cwd=path, check=True)
    subprocess.run([tools / "ld.exe", "-m", "i386pe", "-e", "_start", "audio.o", "-o", "audio.exe"], cwd=path, check=True)
    subprocess.run([path / "audio.exe"], check=True, timeout=5)
print("Audio wait: absent, normal, retry, timeout and failed wait passed.")
