import os
import shutil
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parent
SCRATCH = ROOT / "obj"
SCRATCH.mkdir(exist_ok=True)
BIN = Path(os.environ["MINGW_BIN"]) if "MINGW_BIN" in os.environ else Path(shutil.which("dlltool.exe") or "dlltool.exe").resolve().parent


DDRAW_EXPORTS = [
    (1, "AcquireDDThreadLock"),
    (2, "CompleteCreateSysmemSurface"),
    (3, "D3DParseUnknownCommand"),
    (4, "DDGetAttachedSurfaceLcl"),
    (5, "DDInternalLock"),
    (6, "DDInternalUnlock"),
    (7, "DSoundHelp"),
    (8, "DirectDrawCreate"),
    (9, "DirectDrawCreateClipper"),
    (10, "DirectDrawCreateEx"),
    (11, "DirectDrawEnumerateA"),
    (12, "DirectDrawEnumerateExA"),
    (13, "DirectDrawEnumerateExW"),
    (14, "DirectDrawEnumerateW"),
    (15, "DllCanUnloadNow"),
    (16, "DllGetClassObject"),
    (17, "GetDDSurfaceLocal"),
    (18, "GetOLEThunkData"),
    (19, "GetSurfaceFromDC"),
    (20, "RegisterSpecialCase"),
    (21, "ReleaseDDThreadLock"),
    (22, "SetAppCompatData"),
]

IMPORT_DEFS = {
    "kernel32": (
        "KERNEL32.dll",
        [
            "DisableThreadLibraryCalls@4",
            "InitializeCriticalSection@4",
            "EnterCriticalSection@4",
            "TryEnterCriticalSection@4",
            "LeaveCriticalSection@4",
            "SetEvent@4",
            "WaitForSingleObject@8",
            "GetCurrentThreadId@0",
            "GetTickCount@0",
            "CreateFileA@28",
            "SetFilePointer@16",
            "WriteFile@20",
            "CloseHandle@4",
            "GetSystemDirectoryA@8",
            "LoadLibraryA@4",
            "GetProcAddress@8",
            "VirtualProtect@16",
            "GetCurrentProcess@0",
            "FlushInstructionCache@12",
        ],
    ),
    "user32": (
        "USER32.dll",
        [
            "CreateWindowExA@48",
            "DestroyWindow@4",
            "DefWindowProcA@16",
            "GetClientRect@8",
            "GetCursorPos@4",
            "SetCursorPos@8",
            "ScreenToClient@8",
            "ClientToScreen@8",
            "GetWindowLongA@8",
            "AdjustWindowRectEx@16",
            "InvalidateRect@12",
            "IsIconic@4",
            "GetDC@4",
            "ReleaseDC@8",
        ],
    ),
    "gdi32": (
        "GDI32.dll",
        [
            "SetStretchBltMode@8",
            "SetBrushOrgEx@16",
            "StretchDIBits@52",
            "PatBlt@24",
        ],
    ),
    "d3d9": (
        "d3d9.dll",
        [
            "Direct3DCreate9@4",
        ],
    ),
}

def generate_files():
    # 1. Import .def files
    for key, (dll_name, funcs) in IMPORT_DEFS.items():
        lines = [f"LIBRARY {dll_name}", "EXPORTS"] + funcs
        (SCRATCH / f"imp_{key}.def").write_text("\n".join(lines) + "\n", encoding="ascii")

    # 2. Export ddraw.def
    exp_lines = ["LIBRARY ddraw.dll", "EXPORTS"]
    for ordinal, name in DDRAW_EXPORTS:
        exp_lines.append(f"    {name} = exp_{name} @{ordinal}")
    (SCRATCH / "ddraw_out.def").write_text("\n".join(exp_lines) + "\n", encoding="ascii")

    # 3. Assembly stubs for all 22 ddraw exports
    export_stubs = []
    name_ptrs = []
    name_strs = []
    for idx, (ordinal, name) in enumerate(DDRAW_EXPORTS):
        export_stubs.append(f"""
.globl _exp_{name}
_exp_{name}:
    cmp DWORD PTR [_g_hRealDDraw], 0
    jne 1f
    push ecx
    push edx
    call _EnsureRealDDrawLoaded
    pop edx
    pop ecx
1:
    mov eax, DWORD PTR [_g_pfnDDraw + {idx * 4}]
    test eax, eax
    je 2f
    jmp eax
2:
    mov eax, 0x80004005
    ret
""")
        name_ptrs.append(f"    .long _str_ddraw_{idx}")
        name_strs.append(f'_str_ddraw_{idx}: .asciz "{name}"')

    asm_code = f""".intel_syntax noprefix

.section .rdata,"dr"
_str_ddraw_suffix:
    .asciz "\\\\ddraw.dll"
_str_static_cls:
    .asciz "STATIC"
_str_dummy_title:
    .asciz "MuramasaD3DDummy"
_str_diag_log:
    .asciz "ddraw_diag.log"
_str_hex_digits:
    .asciz "0123456789ABCDEF"

.align 4
_g_ddraw_names:
{chr(10).join(name_ptrs)}

{chr(10).join(name_strs)}

.align 4
_g_bmi1024x576:
    .long 40                # biSize
    .long 1024              # biWidth
    .long -576              # biHeight (top-down)
    .word 1                 # biPlanes
    .word 32                # biBitCount
    .long 0                 # biCompression (BI_RGB)
    .long 2359296           # biSizeImage (1024*576*4)
    .long 0                 # biXPelsPerMeter
    .long 0                 # biYPelsPerMeter
    .long 0                 # biClrUsed
    .long 0                 # biClrImportant

.section .data,"dw"
.align 4
_g_bbMaxW:
    .long 3840
_g_bbMaxH:
    .long 2160

.section .bss,"bw"
.align 4
_g_hRealDDraw:
    .space 4
_g_pfnDDraw:
    .space {len(DDRAW_EXPORTS) * 4}
.balign 16
_g_frame:
    .zero 2359296
_g_csPresent:
    .space 32
_g_csInitDone:
    .space 4
_g_hooksInstalled:
    .space 4

# D3D9 hardware scaler state
_g_hDummyWnd:
    .space 4
_g_d3dOwnerTid:
    .space 4
_g_pD3D:
    .space 4
_g_pD3DDev:
    .space 4
_g_pSysSurf:
    .space 4
_g_pGpuSurf:
    .space 4
_g_pBackBuf:
    .space 4
_g_pendingBorders:
    .space 4
_g_uiSkipCount:
    .space 4
_g_diagLogCount:
    .space 4

.section .text,"xr"

# ============================================================================
# Exported DDRAW forwarding thunks
# ============================================================================
{"".join(export_stubs)}

# ============================================================================
# Trampolines back into original Muramasa_chs.exe functions
# ============================================================================
_Tramp_PresentWindowedGDI:
    mov edx, DWORD PTR ds:[0x005DCAF4]
    mov eax, 0x0048AE86
    jmp eax

_Tramp_GetGameCursorPos:
    mov ecx, DWORD PTR [esp + 4]
    sub esp, 0x18
    mov eax, 0x004689D7
    jmp eax

_Tramp_SetGameCursorPos:
    mov ecx, DWORD PTR [esp + 4]
    sub esp, 0x18
    mov eax, 0x00468AE7
    jmp eax

# ============================================================================
# EnsureRealDDrawLoaded (cdecl, no args)
# ============================================================================
_EnsureRealDDrawLoaded:
    push ebp
    mov ebp, esp
    sub esp, 280
    push ebx
    push esi
    push edi

    cmp DWORD PTR [_g_hRealDDraw], 0
    jne .Lddraw_ready

    push 260
    lea eax, [ebp - 272]
    push eax
    call _GetSystemDirectoryA@8
    test eax, eax
    je .Lddraw_ready

    # Append "\\ddraw.dll" at [ebp - 272 + eax]
    lea edi, [ebp - 272 + eax]
    lea esi, [_str_ddraw_suffix]
.Lcopy_suffix:
    lodsb
    stosb
    test al, al
    jne .Lcopy_suffix

    lea eax, [ebp - 272]
    push eax
    call _LoadLibraryA@4
    test eax, eax
    je .Lddraw_ready
    mov DWORD PTR [_g_hRealDDraw], eax
    mov ebx, eax

    xor esi, esi
.Lresolve_loop:
    cmp esi, {len(DDRAW_EXPORTS)}
    jge .Lddraw_ready
    mov eax, DWORD PTR [_g_ddraw_names + esi * 4]
    push eax
    push ebx
    call _GetProcAddress@8
    mov DWORD PTR [_g_pfnDDraw + esi * 4], eax
    inc esi
    jmp .Lresolve_loop

.Lddraw_ready:
    pop edi
    pop esi
    pop ebx
    mov esp, ebp
    pop ebp
    ret

# ============================================================================
# WriteJump (stdcall: void* src, void* dst, int extraNops)
# ============================================================================
_WriteJump@12:
    push ebp
    mov ebp, esp
    push edi
    mov edx, DWORD PTR [ebp + 8]    # src
    mov eax, DWORD PTR [ebp + 12]   # dst
    mov ecx, DWORD PTR [ebp + 16]   # extraNops
    mov BYTE PTR [edx], 0xE9
    sub eax, edx
    sub eax, 5
    mov DWORD PTR [edx + 1], eax
    test ecx, ecx
    jle .Lwj_done
    lea edi, [edx + 5]
    mov al, 0x90
    rep stosb
.Lwj_done:
    pop edi
    pop ebp
    ret 12

# ============================================================================
# InstallMuramasaHooks (cdecl, no args)
# ============================================================================
_InstallMuramasaHooks:
    push ebp
    mov ebp, esp
    sub esp, 16
    push ebx
    push esi
    push edi

    cmp DWORD PTR [_g_hooksInstalled], 0
    jne .Lhook_exit

    # Verify exact signature bytes of Muramasa_chs.exe in memory:
    # 1) 0x0048D33F: 68 00 00 CA 00 (push 0x00CA0000)
    cmp BYTE PTR ds:[0x0048D33F], 0x68
    jne .Lhook_exit
    cmp DWORD PTR ds:[0x0048D340], 0x00CA0000
    jne .Lhook_exit

    # 2) 0x0046B270: FF 25 44 7A 56 00 (jmp [0x00567A44])
    cmp WORD PTR ds:[0x0046B270], 0x25FF
    jne .Lhook_exit
    cmp DWORD PTR ds:[0x0046B272], 0x00567A44
    jne .Lhook_exit

    # 3) 0x0048AE80: 8B 15 F4 CA 5D 00
    cmp WORD PTR ds:[0x0048AE80], 0x158B
    jne .Lhook_exit
    cmp DWORD PTR ds:[0x0048AE82], 0x005DCAF4
    jne .Lhook_exit

    # 4) 0x004689D0 & 0x00468AE0: 8B 4C 24 04 83 EC 18
    cmp DWORD PTR ds:[0x004689D0], 0x04244C8B
    jne .Lhook_exit
    cmp DWORD PTR ds:[0x00468AE0], 0x04244C8B
    jne .Lhook_exit

    # 5) 0x004696AD: 68 40 02 00 00 EB 23
    cmp BYTE PTR ds:[0x004696AD], 0x68
    jne .Lhook_exit
    cmp DWORD PTR ds:[0x004696AE], 0x00000240
    jne .Lhook_exit

    # Unprotect .text (0x00401000, size 0x000F7000)
    lea eax, [ebp - 4]
    push eax
    push 0x40                       # PAGE_EXECUTE_READWRITE
    push 0x000F7000
    push 0x00401000
    call _VirtualProtect@16
    test eax, eax
    je .Lhook_exit

    # Patch main window styles from 0x00CA0000 -> 0x00CF0000 (WS_OVERLAPPEDWINDOW)
    mov DWORD PTR ds:[0x0048D340], 0x00CF0000
    mov DWORD PTR ds:[0x0048D38C], 0x00CF0000
    mov DWORD PTR ds:[0x0048D177], 0x00CF0000
    mov DWORD PTR ds:[0x0048D1C1], 0x00CF0000

    # Hook 1: Main WndProc master dispatch at 0x0046B270 (6 bytes)
    push 1
    lea eax, [_Hook_MainWndProc@16]
    push eax
    push 0x0046B270
    call _WriteJump@12

    # Hook 2: PresentWindowedGDI at 0x0048AE80 (6 bytes)
    push 1
    lea eax, [_Hook_PresentWindowedGDI]
    push eax
    push 0x0048AE80
    call _WriteJump@12

    # Hook 3: GetGameCursorPos at 0x004689D0 (7 bytes)
    push 2
    lea eax, [_Hook_GetGameCursorPos]
    push eax
    push 0x004689D0
    call _WriteJump@12

    # Hook 4: SetGameCursorPos at 0x00468AE0 (7 bytes)
    push 2
    lea eax, [_Hook_SetGameCursorPos]
    push eax
    push 0x00468AE0
    call _WriteJump@12

    # Hook 5: Movie SetWindowPosition windowed branch at 0x004696AD (7 bytes)
    push 2
    lea eax, [_Hook_MovieSetWindowed]
    push eax
    push 0x004696AD
    call _WriteJump@12

    # Fix 6: Prevent Main UI Thread deadlock in 0x0047BAE0 (TestCooperativeLevel)
    # Original code calls WaitForSingleObject(0x5D490C, 1000) then WaitForSingleObject(0x5D490C, INFINITE)
    # on the Main UI thread, which deadlocks if the Script/Movie thread holds 0x5D490C and calls SendMessage!
    # Change to non-blocking WaitForSingleObject(0x5D490C, 0) and return 0 on WAIT_TIMEOUT so UI keeps pumping messages.
    cmp BYTE PTR ds:[0x0047BB21], 0x68
    jne .Lskip_deadlock_fix
    cmp DWORD PTR ds:[0x0047BB22], 0x000003E8
    jne .Lskip_deadlock_fix
    cmp WORD PTR ds:[0x0047BB30], 0x0D8B
    jne .Lskip_deadlock_fix
    mov DWORD PTR ds:[0x0047BB22], 0
    mov WORD PTR ds:[0x0047BB30], 0x5AEB    # jmp short 0x0047BB8C (return 0 without releasing mutex)
.Lskip_deadlock_fix:

    # Fix 7: Prevent DirectSound streaming audio stop deadlock in 0x0047665E & 0x00475EE4
    # Original code clears [esi+0x108]=0 and calls WaitForSingleObject([esi+0x15c], INFINITE)
    # BEFORE calling IDirectSoundBuffer::Stop() or SetEvent([esi+0x16c]), causing the audio
    # worker thread (0x00477125) to block forever in WaitForMultipleObjects(..., INFINITE)
    # while the caller holds the global audio/engine mutex.
    cmp DWORD PTR ds:[0x0047665E], 0x015C868B
    jne .Lskip_audio_fix1
    cmp WORD PTR ds:[0x00476662], 0x0000
    jne .Lskip_audio_fix1
    cmp WORD PTR ds:[0x00476664], 0xFF6A
    jne .Lskip_audio_fix1
    cmp DWORD PTR ds:[0x00476666], 0x6C15FF50
    jne .Lskip_audio_fix1
    cmp DWORD PTR ds:[0x00476669], 0x004F916C
    jne .Lskip_audio_fix1
    push 10
    lea eax, [_Hook_StopAudioWait]
    push eax
    push 0x0047665E
    call _WriteJump@12
.Lskip_audio_fix1:

    cmp DWORD PTR ds:[0x00475EE4], 0x015C868B
    jne .Lskip_audio_fix2
    cmp WORD PTR ds:[0x00475EE8], 0x0000
    jne .Lskip_audio_fix2
    cmp WORD PTR ds:[0x00475EEA], 0xFF6A
    jne .Lskip_audio_fix2
    cmp DWORD PTR ds:[0x00475EEC], 0x6C15FF50
    jne .Lskip_audio_fix2
    cmp DWORD PTR ds:[0x00475EEF], 0x004F916C
    jne .Lskip_audio_fix2
    push 10
    lea eax, [_Hook_RestartAudioWait]
    push eax
    push 0x00475EE4
    call _WriteJump@12
.Lskip_audio_fix2:

    # Restore original .text protection
    lea eax, [ebp - 8]
    push eax
    push DWORD PTR [ebp - 4]
    push 0x000F7000
    push 0x00401000
    call _VirtualProtect@16

    # Flush instruction cache
    push 0x000F7000
    push 0x00401000
    call _GetCurrentProcess@0
    push eax
    call _FlushInstructionCache@12

    mov DWORD PTR [_g_hooksInstalled], 1

.Lhook_exit:
    pop edi
    pop esi
    pop ebx
    mov esp, ebp
    pop ebp
    ret

# ============================================================================
# UpdateSavedWindowedSize (stdcall: int cw, int ch)
# Updates GoWindowed (0x48D15E) SetRect immediates so exiting fullscreen
# restores the user's current dragged window size.
# ============================================================================
_UpdateSavedWindowedSize@8:
    push ebp
    mov ebp, esp
    sub esp, 8

    lea eax, [ebp - 4]
    push eax
    push 0x40                       # PAGE_EXECUTE_READWRITE
    push 16
    push 0x0048D15E
    call _VirtualProtect@16
    test eax, eax
    je .Lusws_done

    mov eax, DWORD PTR [ebp + 12]   # ch
    mov ecx, DWORD PTR [ebp + 8]    # cw
    mov DWORD PTR ds:[0x0048D15F], eax
    mov DWORD PTR ds:[0x0048D164], ecx

    lea eax, [ebp - 8]
    push eax
    push DWORD PTR [ebp - 4]
    push 16
    push 0x0048D15E
    call _VirtualProtect@16

    push 16
    push 0x0048D15E
    call _GetCurrentProcess@0
    push eax
    call _FlushInstructionCache@12

.Lusws_done:
    mov esp, ebp
    pop ebp
    ret 8

# ============================================================================
# GetWindowFrameDelta (stdcall: HWND hWnd, int* outFrameW, int* outFrameH)
# ============================================================================
_GetWindowFrameDelta@12:
    push ebp
    mov ebp, esp
    sub esp, 24
    push esi
    push edi

    mov DWORD PTR [ebp - 16], 0
    mov DWORD PTR [ebp - 12], 0
    mov DWORD PTR [ebp - 8], 0
    mov DWORD PTR [ebp - 4], 0

    push -20                        # GWL_EXSTYLE
    push DWORD PTR [ebp + 8]
    call _GetWindowLongA@8
    mov edi, eax

    push -16                        # GWL_STYLE
    push DWORD PTR [ebp + 8]
    call _GetWindowLongA@8
    mov esi, eax

    push edi                        # dwExStyle
    push 0                          # bMenu = FALSE
    push esi                        # dwStyle
    lea eax, [ebp - 16]
    push eax                        # lpRect
    call _AdjustWindowRectEx@16

    mov eax, DWORD PTR [ebp - 8]
    sub eax, DWORD PTR [ebp - 16]   # frameW = right - left
    mov ecx, DWORD PTR [ebp + 12]
    mov DWORD PTR [ecx], eax

    mov eax, DWORD PTR [ebp - 4]
    sub eax, DWORD PTR [ebp - 12]   # frameH = bottom - top
    mov ecx, DWORD PTR [ebp + 16]
    mov DWORD PTR [ecx], eax

    pop edi
    pop esi
    mov esp, ebp
    pop ebp
    ret 12

# ============================================================================
# ComputeViewport (stdcall: HWND hWnd, RECT* outClient, RECT* outVP)
# Computes exact 16:9 viewport inside hWnd's client rect.
# ============================================================================
_ComputeViewport@12:
    push ebp
    mov ebp, esp
    push ebx
    push esi
    push edi

    mov esi, DWORD PTR [ebp + 12]   # outClient
    mov edi, DWORD PTR [ebp + 16]   # outVP

    mov DWORD PTR [esi], 0
    mov DWORD PTR [esi + 4], 0
    mov DWORD PTR [esi + 8], 1024
    mov DWORD PTR [esi + 12], 576

    push esi
    push DWORD PTR [ebp + 8]
    call _GetClientRect@8

    mov ebx, DWORD PTR [esi + 8]
    sub ebx, DWORD PTR [esi]        # cw
    cmp ebx, 1
    jge 1f
    mov ebx, 1
1:
    mov ecx, DWORD PTR [esi + 12]
    sub ecx, DWORD PTR [esi + 4]    # ch
    cmp ecx, 1
    jge 2f
    mov ecx, 1
2:
    # Compare cw * 9 vs ch * 16
    imul eax, ebx, 9
    mov edx, ecx
    shl edx, 4                      # ch * 16
    sub eax, edx                    # diff = cw*9 - ch*16
    cmp eax, -16
    jl .Lvp_letterbox               # cw*9 < ch*16 -> taller than 16:9
    cmp eax, 16
    jg .Lvp_pillarbox               # cw*9 > ch*16 -> wider than 16:9

    # Within 1px of exact 16:9 -> fill full client area
    mov DWORD PTR [edi], 0
    mov DWORD PTR [edi + 4], 0
    mov DWORD PTR [edi + 8], ebx
    mov DWORD PTR [edi + 12], ecx
    jmp .Lvp_done

.Lvp_letterbox:
    # vpW = cw, vpH = (cw * 9 + 8) / 16
    imul eax, ebx, 9
    add eax, 8
    sar eax, 4
    cmp eax, 1
    jge 3f
    mov eax, 1
3:
    mov edx, ecx
    sub edx, eax
    sar edx, 1                      # vpY = (ch - vpH) / 2
    mov DWORD PTR [edi], 0
    mov DWORD PTR [edi + 4], edx
    mov DWORD PTR [edi + 8], ebx
    add eax, edx
    mov DWORD PTR [edi + 12], eax
    jmp .Lvp_done

.Lvp_pillarbox:
    # vpH = ch, vpW = (ch * 16 + 4) / 9
    mov eax, ecx
    shl eax, 4
    add eax, 4
    cdq
    mov esi, 9
    idiv esi                        # eax = vpW
    cmp eax, 1
    jge 4f
    mov eax, 1
4:
    mov edx, ebx
    sub edx, eax
    sar edx, 1                      # vpX = (cw - vpW) / 2
    mov DWORD PTR [edi], edx
    mov DWORD PTR [edi + 4], 0
    add eax, edx
    mov DWORD PTR [edi + 8], eax
    mov DWORD PTR [edi + 12], ecx

.Lvp_done:
    pop edi
    pop esi
    pop ebx
    pop ebp
    ret 12

# ============================================================================
# FloorScaleCoord (stdcall: int delta, int targetRange, int vpSize)
# Returns floor((delta * targetRange) / vpSize)
# ============================================================================
_FloorScaleCoord@12:
    push ebp
    mov ebp, esp
    mov ecx, DWORD PTR [ebp + 16]   # vpSize
    cmp ecx, 1
    jge 1f
    mov ecx, 1
1:
    mov eax, DWORD PTR [ebp + 8]    # delta
    test eax, eax
    js .Lfsc_neg

    imul eax, DWORD PTR [ebp + 12]  # delta * targetRange
    cdq
    idiv ecx
    pop ebp
    ret 12

.Lfsc_neg:
    neg eax
    imul eax, DWORD PTR [ebp + 12]
    add eax, ecx
    dec eax
    cdq
    idiv ecx
    neg eax
    pop ebp
    ret 12

# ============================================================================
# Hook_GetGameCursorPos (cdecl: HWND hWnd, int* outX, int* outY)
# ============================================================================
_Hook_GetGameCursorPos:
    # Check fullscreen
    cmp DWORD PTR ds:[0x005DCEC4], 0
    jne _Tramp_GetGameCursorPos

    # Check SubWindow
    mov eax, DWORD PTR [esp + 4]
    test eax, eax
    je _Tramp_GetGameCursorPos
    cmp eax, DWORD PTR ds:[0x005DCEB0]
    je _Tramp_GetGameCursorPos

    push ebp
    mov ebp, esp
    sub esp, 40                     # [ebp-8]: POINT, [ebp-24]: rcClient, [ebp-40]: rcVP
    push esi
    push edi

    lea eax, [ebp - 8]
    push eax
    call _GetCursorPos@4

    lea eax, [ebp - 8]
    push eax
    push DWORD PTR [ebp + 8]        # hWnd
    call _ScreenToClient@8

    lea eax, [ebp - 40]
    push eax
    lea eax, [ebp - 24]
    push eax
    push DWORD PTR [ebp + 8]
    call _ComputeViewport@12

    # vpW = rcVP.right - rcVP.left
    mov eax, DWORD PTR [ebp - 32]
    sub eax, DWORD PTR [ebp - 40]
    push eax                        # vpW
    push 1024                       # targetRange
    mov ecx, DWORD PTR [ebp - 8]
    sub ecx, DWORD PTR [ebp - 40]   # pt.x - vpX
    push ecx
    call _FloorScaleCoord@12
    mov edi, DWORD PTR [ebp + 12]   # outX
    mov DWORD PTR [edi], eax

    # vpH = rcVP.bottom - rcVP.top
    mov eax, DWORD PTR [ebp - 28]
    sub eax, DWORD PTR [ebp - 36]
    push eax                        # vpH
    push 576                        # targetRange
    mov ecx, DWORD PTR [ebp - 4]
    sub ecx, DWORD PTR [ebp - 36]   # pt.y - vpY
    push ecx
    call _FloorScaleCoord@12
    mov edi, DWORD PTR [ebp + 16]   # outY
    mov DWORD PTR [edi], eax

    pop edi
    pop esi
    mov esp, ebp
    pop ebp
    ret

# ============================================================================
# Hook_SetGameCursorPos (cdecl: HWND hWnd, int gameX, int gameY)
# ============================================================================
_Hook_SetGameCursorPos:
    cmp DWORD PTR ds:[0x005DCEC4], 0
    jne _Tramp_SetGameCursorPos

    mov eax, DWORD PTR [esp + 4]
    test eax, eax
    je _Tramp_SetGameCursorPos
    cmp eax, DWORD PTR ds:[0x005DCEB0]
    je _Tramp_SetGameCursorPos

    push ebp
    mov ebp, esp
    sub esp, 40                     # [ebp-8]: POINT, [ebp-24]: rcClient, [ebp-40]: rcVP
    push ebx
    push esi
    push edi

    lea eax, [ebp - 40]
    push eax
    lea eax, [ebp - 24]
    push eax
    push DWORD PTR [ebp + 8]        # hWnd
    call _ComputeViewport@12

    mov esi, DWORD PTR [ebp - 32]
    sub esi, DWORD PTR [ebp - 40]   # esi = vpW
    mov edi, DWORD PTR [ebp - 28]
    sub edi, DWORD PTR [ebp - 36]   # edi = vpH

    # Check if current cursor already maps to (gameX, gameY) to avoid subpixel snap
    lea eax, [ebp - 8]
    push eax
    call _GetCursorPos@4
    lea eax, [ebp - 8]
    push eax
    push DWORD PTR [ebp + 8]
    call _ScreenToClient@8

    push esi
    push 1024
    mov eax, DWORD PTR [ebp - 8]
    sub eax, DWORD PTR [ebp - 40]
    push eax
    call _FloorScaleCoord@12
    cmp eax, DWORD PTR [ebp + 12]   # == gameX?
    jne .Lsetcur_do

    push edi
    push 576
    mov eax, DWORD PTR [ebp - 4]
    sub eax, DWORD PTR [ebp - 36]
    push eax
    call _FloorScaleCoord@12
    cmp eax, DWORD PTR [ebp + 16]   # == gameY?
    je .Lsetcur_done

.Lsetcur_do:
    # pt.x = vpX + ((gameX * 2 + 1) * vpW) / 2048
    mov eax, DWORD PTR [ebp + 12]
    lea eax, [eax * 2 + 1]
    imul eax, esi
    cdq
    mov ecx, 2048
    idiv ecx
    add eax, DWORD PTR [ebp - 40]
    mov DWORD PTR [ebp - 8], eax

    # pt.y = vpY + ((gameY * 2 + 1) * vpH) / 1152
    mov eax, DWORD PTR [ebp + 16]
    lea eax, [eax * 2 + 1]
    imul eax, edi
    cdq
    mov ecx, 1152
    idiv ecx
    add eax, DWORD PTR [ebp - 36]
    mov DWORD PTR [ebp - 4], eax

    lea eax, [ebp - 8]
    push eax
    push DWORD PTR [ebp + 8]
    call _ClientToScreen@8

    push DWORD PTR [ebp - 4]
    push DWORD PTR [ebp - 8]
    call _SetCursorPos@8

.Lsetcur_done:
    pop edi
    pop esi
    pop ebx
    mov esp, ebp
    pop ebp
    ret

# ============================================================================
# UpdateVideoWindowForHwnd (stdcall: HWND hWnd)
# Positions DirectShow IVideoWindow (0x005DCFB0) into the 16:9 viewport
# ============================================================================
_UpdateVideoWindowForHwnd@4:
    push ebp
    mov ebp, esp
    sub esp, 32                     # [ebp-16]: rcClient, [ebp-32]: rcVP
    push esi

    mov esi, DWORD PTR ds:[0x005DCFB0]
    test esi, esi
    je .Luv_done

    lea eax, [ebp - 32]
    push eax
    lea eax, [ebp - 16]
    push eax
    push DWORD PTR [ebp + 8]
    call _ComputeViewport@12

    mov eax, DWORD PTR [ebp - 20]
    sub eax, DWORD PTR [ebp - 28]   # vpH = bottom - top
    mov edx, DWORD PTR [ebp - 24]
    sub edx, DWORD PTR [ebp - 32]   # vpW = right - left

    mov ecx, DWORD PTR [esi]        # IVideoWindow vtable
    push eax                        # Height
    push edx                        # Width
    push DWORD PTR [ebp - 28]       # Top
    push DWORD PTR [ebp - 32]       # Left
    push esi                        # this
    call DWORD PTR [ecx + 0x9C]     # IVideoWindow::SetWindowPosition

.Luv_done:
    pop esi
    mov esp, ebp
    pop ebp
    ret 4

# ============================================================================
# SafeWaitAudioThread (stdcall: void* audioObj)
# Signals the audio stop event [esi+0x16c] before/while waiting for [esi+0x15c]
# so the DirectSound streaming worker thread cannot hang in WaitForMultipleObjects.
# ============================================================================
_SafeWaitAudioThread@4:
    push ebp
    mov ebp, esp
    push ebx
    push esi
    push edi

    mov esi, DWORD PTR [ebp + 8]
    test esi, esi
    je .Lswat_absent
    mov ebx, DWORD PTR [esi + 0x15C]        # hThread
    test ebx, ebx
    je .Lswat_absent
    cmp ebx, -1
    je .Lswat_absent

    xor edi, edi                            # retry count
.Lswat_loop:
    mov eax, DWORD PTR [esi + 0x16C]        # hStopEvent (3rd DirectSound notify event)
    test eax, eax
    je .Lswat_wait
    cmp eax, -1
    je .Lswat_wait
    push eax
    call _SetEvent@4

.Lswat_wait:
    push 200                                # 200 ms timeout per attempt
    push ebx
    call _WaitForSingleObject@8
    cmp eax, 0x00000102                     # WAIT_TIMEOUT
    je .Lswat_timeout
    test eax, eax
    jz .Lswat_done
    push eax
    push 6                                  # EV=6: wait failed
    call _LogDiag@8
    jmp .Lswat_failed
.Lswat_timeout:

    inc edi
    cmp edi, 1
    jne .Lswat_chk_max
    push ebx
    push 4                                  # EV=4: audio thread wait timeout, retrying SetEvent
    call _LogDiag@8

.Lswat_chk_max:
    cmp edi, 25                             # up to 5 seconds total
    jl .Lswat_loop
    push ebx
    push 5                                  # EV=5: audio thread still alive after 5s cap
    call _LogDiag@8

.Lswat_failed:
    mov eax, 1                              # abort without reusing a live worker
    jmp .Lswat_done
.Lswat_absent:
    xor eax, eax                            # no active worker
.Lswat_done:
    pop edi
    pop esi
    pop ebx
    pop ebp
    ret 4

_Hook_StopAudioWait:
    push esi
    call _SafeWaitAudioThread@4
    test eax, eax
    jz .Lstop_ready
    mov eax, 0x00476682                     # original stop failure epilogue
    jmp eax
.Lstop_ready:
    mov eax, 0x0047666D
    jmp eax

_Hook_RestartAudioWait:
    push esi
    call _SafeWaitAudioThread@4
    test eax, eax
    jz .Lrestart_ready
    xor eax, eax                            # do not close handle or spawn another worker
    pop edi
    ret
.Lrestart_ready:
    mov eax, 0x00475EF3
    jmp eax

# ============================================================================
# Hook_MovieSetWindowed (jumped from 0x004696AD when g_isFullscreen == 0)
# esi holds hWnd (g_hWndMain); returns by jumping to 0x004696F4
# ============================================================================
_Hook_MovieSetWindowed:
    push esi
    call _UpdateVideoWindowForHwnd@4
    mov eax, 0x004696F4
    jmp eax

# ============================================================================
# _FormatHex8 (internal: eax = value, edi = out ptr; advances edi by 8)
# ============================================================================
_FormatHex8:
    mov ecx, 8
1:
    rol eax, 4
    mov edx, eax
    and edx, 0xF
    mov dl, BYTE PTR [_str_hex_digits + edx]
    mov BYTE PTR [edi], dl
    inc edi
    dec ecx
    jne 1b
    ret

# ============================================================================
# _LogDiag (stdcall: DWORD eventCode, DWORD extraVal)
# Appends a single diagnostic line to ddraw_diag.log on contention/error only.
# ============================================================================
_LogDiag@8:
    push ebp
    mov ebp, esp
    sub esp, 64                     # [ebp-60..-13]: 48-byte line, [ebp-4]: dwWritten
    push ebx
    push esi
    push edi

    cmp DWORD PTR [_g_diagLogCount], 64
    jge .Lld_exit
    inc DWORD PTR [_g_diagLogCount]

    lea edi, [ebp - 60]
    mov BYTE PTR [edi], 0x54        # 'T'
    mov BYTE PTR [edi + 1], 0x3D    # '='
    add edi, 2
    call _GetTickCount@0
    call _FormatHex8

    mov BYTE PTR [edi], 0x20        # ' '
    mov BYTE PTR [edi + 1], 0x54    # 'T'
    mov BYTE PTR [edi + 2], 0x49    # 'I'
    mov BYTE PTR [edi + 3], 0x44    # 'D'
    mov BYTE PTR [edi + 4], 0x3D    # '='
    add edi, 5
    call _GetCurrentThreadId@0
    call _FormatHex8

    mov BYTE PTR [edi], 0x20        # ' '
    mov BYTE PTR [edi + 1], 0x45    # 'E'
    mov BYTE PTR [edi + 2], 0x56    # 'V'
    mov BYTE PTR [edi + 3], 0x3D    # '='
    add edi, 4
    mov eax, DWORD PTR [ebp + 8]
    call _FormatHex8

    mov BYTE PTR [edi], 0x20        # ' '
    mov BYTE PTR [edi + 1], 0x56    # 'V'
    mov BYTE PTR [edi + 2], 0x3D    # '='
    add edi, 3
    mov eax, DWORD PTR [ebp + 12]
    call _FormatHex8

    mov BYTE PTR [edi], 0x0D        # CR
    mov BYTE PTR [edi + 1], 0x0A    # LF

    push 0                          # hTemplateFile
    push 0x80                       # FILE_ATTRIBUTE_NORMAL
    push 4                          # OPEN_ALWAYS
    push 0                          # lpSecurityAttributes
    push 3                          # FILE_SHARE_READ | FILE_SHARE_WRITE
    push 0x40000000                 # GENERIC_WRITE
    lea eax, [_str_diag_log]
    push eax
    call _CreateFileA@28
    cmp eax, -1
    je .Lld_exit
    mov esi, eax

    push 2                          # FILE_END
    push 0
    push 0
    push esi
    call _SetFilePointer@16

    push 0
    lea eax, [ebp - 4]
    push eax
    push 48
    lea eax, [ebp - 60]
    push eax
    push esi
    call _WriteFile@20

    push esi
    call _CloseHandle@4

.Lld_exit:
    pop edi
    pop esi
    pop ebx
    mov esp, ebp
    pop ebp
    ret 8

# ============================================================================
# ReleaseD3D9Presenter (cdecl, caller holds _g_csPresent)
# ============================================================================
_ReleaseD3D9Presenter:
    mov eax, DWORD PTR [_g_pBackBuf]
    test eax, eax
    je 1f
    mov ecx, DWORD PTR [eax]
    push eax
    call DWORD PTR [ecx + 8]
    mov DWORD PTR [_g_pBackBuf], 0
1:
    mov eax, DWORD PTR [_g_pGpuSurf]
    test eax, eax
    je 2f
    mov ecx, DWORD PTR [eax]
    push eax
    call DWORD PTR [ecx + 8]
    mov DWORD PTR [_g_pGpuSurf], 0
2:
    mov eax, DWORD PTR [_g_pSysSurf]
    test eax, eax
    je 3f
    mov ecx, DWORD PTR [eax]
    push eax
    call DWORD PTR [ecx + 8]
    mov DWORD PTR [_g_pSysSurf], 0
3:
    mov eax, DWORD PTR [_g_pD3DDev]
    test eax, eax
    je 4f
    mov ecx, DWORD PTR [eax]
    push eax
    call DWORD PTR [ecx + 8]
    mov DWORD PTR [_g_pD3DDev], 0
4:
    mov eax, DWORD PTR [_g_pD3D]
    test eax, eax
    je 5f
    mov ecx, DWORD PTR [eax]
    push eax
    call DWORD PTR [ecx + 8]
    mov DWORD PTR [_g_pD3D], 0
5:
    mov eax, DWORD PTR [_g_hDummyWnd]
    test eax, eax
    je 6f
    # Only destroy the dummy HWND on the thread that created it
    call _GetCurrentThreadId@0
    cmp eax, DWORD PTR [_g_d3dOwnerTid]
    jne 55f
    push DWORD PTR [_g_hDummyWnd]
    call _DestroyWindow@4
55:
    mov DWORD PTR [_g_hDummyWnd], 0
    mov DWORD PTR [_g_d3dOwnerTid], 0
6:
    ret

# ============================================================================
# InitD3D9Presenter (cdecl, caller holds _g_csPresent)
# Returns 1 on success, 0 on failure
# ============================================================================
_InitD3D9Presenter:
    push ebp
    mov ebp, esp
    sub esp, 64                     # D3DPRESENT_PARAMETERS (56 bytes) at [ebp-56]
    push ebx
    push esi
    push edi

    cmp DWORD PTR [_g_pD3DDev], 0
    jne .Lid3d_ok

    push 32                         # D3D_SDK_VERSION = 32
    call _Direct3DCreate9@4
    test eax, eax
    je .Lid3d_fail
    mov DWORD PTR [_g_pD3D], eax

    # Create hidden 1x1 dummy window so D3D9 never hooks g_hWndMain
    push 0
    push 0
    push 0
    push 0
    push 1
    push 1
    push 0
    push 0
    push 0x80000000                 # WS_POPUP (hidden)
    lea eax, [_str_dummy_title]
    push eax
    lea eax, [_str_static_cls]
    push eax
    push 0
    call _CreateWindowExA@48
    test eax, eax
    je .Lid3d_fail
    mov DWORD PTR [_g_hDummyWnd], eax
    call _GetCurrentThreadId@0
    mov DWORD PTR [_g_d3dOwnerTid], eax

    # Zero D3DPRESENT_PARAMETERS (14 dwords = 56 bytes)
    lea edi, [ebp - 56]
    xor eax, eax
    mov ecx, 14
    rep stosd

    mov DWORD PTR [ebp - 56], 3840          # BackBufferWidth
    mov DWORD PTR [ebp - 52], 2160          # BackBufferHeight
    mov DWORD PTR [ebp - 48], 22            # D3DFMT_X8R8G8B8
    mov DWORD PTR [ebp - 44], 1             # BackBufferCount = 1
    mov DWORD PTR [ebp - 32], 3             # D3DSWAPEFFECT_COPY = 3
    mov eax, DWORD PTR [_g_hDummyWnd]
    mov DWORD PTR [ebp - 28], eax           # hDeviceWindow
    mov DWORD PTR [ebp - 24], 1             # Windowed = TRUE
    mov DWORD PTR [ebp - 4], 0x80000000     # D3DPRESENT_INTERVAL_IMMEDIATE

    mov DWORD PTR [_g_bbMaxW], 3840
    mov DWORD PTR [_g_bbMaxH], 2160

    mov esi, DWORD PTR [_g_pD3D]
    mov ecx, DWORD PTR [esi]
    lea eax, [_g_pD3DDev]
    push eax                                # ppReturnedDeviceInterface
    lea eax, [ebp - 56]
    push eax                                # pPresentationParameters
    push 0x24                               # D3DCREATE_SOFTWARE_VERTEXPROCESSING | D3DCREATE_MULTITHREADED
    push DWORD PTR [_g_hDummyWnd]           # hFocusWindow
    push 1                                  # D3DDEVTYPE_HAL
    push 0                                  # D3DADAPTER_DEFAULT
    push esi                                # this
    call DWORD PTR [ecx + 0x40]             # IDirect3D9::CreateDevice
    test eax, eax
    jge .Lid3d_dev_ok

    # Fallback try 2560x1440 backbuffer if 3840x2160 rejected
    mov DWORD PTR [ebp - 56], 2560
    mov DWORD PTR [ebp - 52], 1440
    mov DWORD PTR [_g_bbMaxW], 2560
    mov DWORD PTR [_g_bbMaxH], 1440
    mov esi, DWORD PTR [_g_pD3D]
    mov ecx, DWORD PTR [esi]
    lea eax, [_g_pD3DDev]
    push eax
    lea eax, [ebp - 56]
    push eax
    push 0x24
    push DWORD PTR [_g_hDummyWnd]
    push 1
    push 0
    push esi
    call DWORD PTR [ecx + 0x40]
    test eax, eax
    jl .Lid3d_fail

.Lid3d_dev_ok:
    # Create pSysSurf: 1024x576 X8R8G8B8 D3DPOOL_SYSTEMMEM (2)
    mov esi, DWORD PTR [_g_pD3DDev]
    mov ecx, DWORD PTR [esi]
    push 0
    lea eax, [_g_pSysSurf]
    push eax
    push 2                                  # D3DPOOL_SYSTEMMEM
    push 22                                 # D3DFMT_X8R8G8B8
    push 576
    push 1024
    push esi
    call DWORD PTR [ecx + 0x90]             # CreateOffscreenPlainSurface
    test eax, eax
    jl .Lid3d_fail

    # Create pGpuSurf: 1024x576 X8R8G8B8 D3DPOOL_DEFAULT (0)
    mov esi, DWORD PTR [_g_pD3DDev]
    mov ecx, DWORD PTR [esi]
    push 0
    lea eax, [_g_pGpuSurf]
    push eax
    push 0                                  # D3DPOOL_DEFAULT
    push 22                                 # D3DFMT_X8R8G8B8
    push 576
    push 1024
    push esi
    call DWORD PTR [ecx + 0x90]             # CreateOffscreenPlainSurface
    test eax, eax
    jl .Lid3d_fail

    # GetBackBuffer(0, 0, D3DBACKBUFFER_TYPE_MONO=0, &_g_pBackBuf)
    mov esi, DWORD PTR [_g_pD3DDev]
    mov ecx, DWORD PTR [esi]
    lea eax, [_g_pBackBuf]
    push eax
    push 0
    push 0
    push 0
    push esi
    call DWORD PTR [ecx + 0x48]             # GetBackBuffer
    test eax, eax
    jl .Lid3d_fail

.Lid3d_ok:
    mov eax, 1
    pop edi
    pop esi
    pop ebx
    mov esp, ebp
    pop ebp
    ret

.Lid3d_fail:
    call _ReleaseD3D9Presenter
    xor eax, eax
    pop edi
    pop esi
    pop ebx
    mov esp, ebp
    pop ebp
    ret

# ============================================================================
# PresentScaledFrame (stdcall: HWND hWnd, int paintBorders)
# ============================================================================
# ESI = engine DIB. Hook already clamps left/top >= 0 and right <= 1024.
# Original BitBlt uses exclusive right and inclusive bottom.
_MergeDirty:
    mov eax, DWORD PTR ds:[0x005DCAF4]
    mov edx, DWORD PTR ds:[0x005DCAF8]
    mov ecx, DWORD PTR ds:[0x005DCAFC]
    cmp ecx, eax
    jle .Lmerge_done
    sub ecx, eax
    mov edi, DWORD PTR ds:[0x005DCB00]
    cmp edi, 575
    jle 1f
    mov edi, 575
1:
    cmp edi, edx
    jl .Lmerge_done
    sub edi, edx
    inc edi
    shl edx, 10
    add eax, edx
    mov edx, edi
    lea esi, [esi + eax*4]
    lea edi, [_g_frame + eax*4]
    mov eax, 1024
    sub eax, ecx
    shl eax, 2
    cld
.Lmerge_row:
    push ecx
    rep movsd
    pop ecx
    add esi, eax
    add edi, eax
    dec edx
    jne .Lmerge_row
.Lmerge_done:
    ret

_PresentScaledFrame@8:
    push ebp
    mov ebp, esp
    sub esp, 64
    # Stack layout:
    # [ebp-16 .. -1]  : rcClient (left, top, right, bottom)
    # [ebp-32 .. -17] : rcVP     (left, top, right, bottom)
    # [ebp-48 .. -33] : bbRect   (0, 0, bbW, bbH)
    # [ebp-56 .. -49] : D3DLOCKED_RECT (Pitch, pBits)
    # [ebp-60]        : pSrcBits
    push ebx
    push esi
    push edi

    mov ebx, DWORD PTR [ebp + 8]            # hWnd
    test ebx, ebx
    je .Lpsf_exit

    # Check offscreen surface struct at 0x005DCC04
    mov eax, DWORD PTR ds:[0x005DCC04]
    test eax, eax
    je .Lpsf_exit
    cmp DWORD PTR [eax], 1
    jne .Lpsf_exit
    mov ecx, DWORD PTR [eax + 0x20]         # pSrcBits (1024x576 top-down 32bpp)
    test ecx, ecx
    je .Lpsf_exit
    mov DWORD PTR [ebp - 60], ecx

    # UI thread repaints (paintBorders != 0) must never block on the render lock.
    cmp DWORD PTR [ebp + 12], 0
    je .Lpsf_enter_render

    lea eax, [_g_csPresent]
    push eax
    call _TryEnterCriticalSection@4
    test eax, eax
    jne .Lcached

    mov DWORD PTR [_g_pendingBorders], 1
    inc DWORD PTR [_g_uiSkipCount]
    mov eax, DWORD PTR [_g_uiSkipCount]
    cmp eax, 1
    je .Lpsf_log_skip
    cmp eax, 8
    je .Lpsf_log_skip
    cmp eax, 32
    je .Lpsf_log_skip
    cmp eax, 64
    jne .Lpsf_exit
.Lpsf_log_skip:
    push eax
    push 1
    call _LogDiag@8
    jmp .Lpsf_exit

.Lpsf_enter_render:
    lea eax, [_g_csPresent]
    push eax
    call _EnterCriticalSection@4
    mov esi, DWORD PTR [ebp - 60]
    call _MergeDirty

.Lcached:
    lea eax, [_g_frame]
    mov DWORD PTR [ebp - 60], eax
    push ebx
    call _IsIconic@4
    test eax, eax
    jne .Lpsf_leave_cs

    lea eax, [ebp - 32]
    push eax
    lea eax, [ebp - 16]
    push eax
    push ebx
    call _ComputeViewport@12

    mov eax, DWORD PTR [ebp - 24]
    sub eax, DWORD PTR [ebp - 32]           # vpW
    jle .Lpsf_leave_cs
    mov ecx, DWORD PTR [ebp - 20]
    sub ecx, DWORD PTR [ebp - 28]           # vpH
    jle .Lpsf_leave_cs

    # UI repaints use cached GDI blit only; keep D3D9 strictly render-thread owned.
    cmp DWORD PTR [ebp + 12], 0
    jne .Lpsf_gdi_fallback

    # Try D3D9 hardware bilinear scaling
    cmp DWORD PTR [_g_pD3DDev], 0
    jne .Lpsf_have_d3d
    call _InitD3D9Presenter
    test eax, eax
    jne .Lpsf_have_d3d
    push 0
    push 2
    call _LogDiag@8
    jmp .Lpsf_gdi_fallback

.Lpsf_have_d3d:
    # Lock pSysSurf
    mov esi, DWORD PTR [_g_pSysSurf]
    mov ecx, DWORD PTR [esi]
    push 0                                  # Flags
    push 0                                  # pRect = NULL (full 1024x576)
    lea eax, [ebp - 56]
    push eax                                # &lockedRect
    push esi
    call DWORD PTR [ecx + 0x34]             # IDirect3DSurface9::LockRect
    test eax, eax
    jl .Lpsf_d3d_err

    mov esi, DWORD PTR [ebp - 60]           # src = pSrcBits
    mov edi, DWORD PTR [ebp - 52]           # dst = lockedRect.pBits
    mov edx, DWORD PTR [ebp - 56]           # pitch = lockedRect.Pitch
    cmp edx, 4096
    jne .Lpsf_copy_rows
    mov ecx, 589824                         # 1024 * 576 dwords
    rep movsd
    jmp .Lpsf_unlock

.Lpsf_copy_rows:
    mov eax, 576
.Lpsf_row_loop:
    mov ecx, 1024
    push edi
    rep movsd
    pop edi
    add edi, edx
    dec eax
    jne .Lpsf_row_loop

.Lpsf_unlock:
    mov esi, DWORD PTR [_g_pSysSurf]
    mov ecx, DWORD PTR [esi]
    push esi
    call DWORD PTR [ecx + 0x38]             # IDirect3DSurface9::UnlockRect

    # UpdateSurface(pSysSurf, NULL, pGpuSurf, NULL)
    mov esi, DWORD PTR [_g_pD3DDev]
    mov ecx, DWORD PTR [esi]
    push 0
    push DWORD PTR [_g_pGpuSurf]
    push 0
    push DWORD PTR [_g_pSysSurf]
    push esi
    call DWORD PTR [ecx + 0x78]             # UpdateSurface
    test eax, eax
    jl .Lpsf_d3d_err

    # bbRect = (0, 0, min(vpW, _g_bbMaxW), min(vpH, _g_bbMaxH))
    mov eax, DWORD PTR [ebp - 24]
    sub eax, DWORD PTR [ebp - 32]           # vpW
    cmp eax, DWORD PTR [_g_bbMaxW]
    jle 1f
    mov eax, DWORD PTR [_g_bbMaxW]
1:
    mov edx, DWORD PTR [ebp - 20]
    sub edx, DWORD PTR [ebp - 28]           # vpH
    cmp edx, DWORD PTR [_g_bbMaxH]
    jle 2f
    mov edx, DWORD PTR [_g_bbMaxH]
2:
    mov DWORD PTR [ebp - 48], 0
    mov DWORD PTR [ebp - 44], 0
    mov DWORD PTR [ebp - 40], eax
    mov DWORD PTR [ebp - 36], edx

    # StretchRect(pGpuSurf, NULL, pBackBuf, &bbRect, D3DTEXF_LINEAR=2)
    mov esi, DWORD PTR [_g_pD3DDev]
    mov ecx, DWORD PTR [esi]
    push 2                                  # D3DTEXF_LINEAR
    lea eax, [ebp - 48]
    push eax                                # &bbRect
    push DWORD PTR [_g_pBackBuf]
    push 0
    push DWORD PTR [_g_pGpuSurf]
    push esi
    call DWORD PTR [ecx + 0x88]             # StretchRect
    test eax, eax
    jl .Lpsf_d3d_err

    # Present(&bbRect, &rcVP, hWnd, NULL)
    mov esi, DWORD PTR [_g_pD3DDev]
    mov ecx, DWORD PTR [esi]
    push 0                                  # pDirtyRegion = NULL
    push ebx                                # hDestWindowOverride = hWnd
    lea eax, [ebp - 32]
    push eax                                # &rcVP
    lea eax, [ebp - 48]
    push eax                                # &bbRect
    push esi
    call DWORD PTR [ecx + 0x44]             # Present
    test eax, eax
    jge .Lpsf_borders

.Lpsf_d3d_err:
    push eax
    push 3
    call _LogDiag@8
    call _ReleaseD3D9Presenter

.Lpsf_gdi_fallback:
    push ebx
    call _GetDC@4
    mov esi, eax
    test esi, esi
    je .Lpsf_borders

    push 4                                  # HALFTONE
    push esi
    call _SetStretchBltMode@8

    push 0
    push 0
    push 0
    push esi
    call _SetBrushOrgEx@16

    push 0x00CC0020                         # SRCCOPY
    push 0                                  # DIB_RGB_COLORS
    lea eax, [_g_bmi1024x576]
    push eax
    push DWORD PTR [ebp - 60]               # pSrcBits
    push 576                                # nSrcHeight
    push 1024                               # nSrcWidth
    push 0                                  # YSrc
    push 0                                  # XSrc
    mov eax, DWORD PTR [ebp - 20]
    sub eax, DWORD PTR [ebp - 28]
    push eax                                # nDestHeight = vpH
    mov eax, DWORD PTR [ebp - 24]
    sub eax, DWORD PTR [ebp - 32]
    push eax                                # nDestWidth = vpW
    push DWORD PTR [ebp - 28]               # YDest = vpY
    push DWORD PTR [ebp - 32]               # XDest = vpX
    push esi
    call _StretchDIBits@52

    push esi
    push ebx
    call _ReleaseDC@8

.Lpsf_borders:
    cmp DWORD PTR [ebp + 12], 0
    jne .Lpsf_chk_bars
    cmp DWORD PTR [_g_pendingBorders], 0
    je .Lpsf_leave_cs
    mov DWORD PTR [_g_pendingBorders], 0

.Lpsf_chk_bars:
    # Check if letterbox or pillarbox bars exist
    mov eax, DWORD PTR [ebp - 32]           # vp.left
    or eax, DWORD PTR [ebp - 28]            # | vp.top
    jne .Lpsf_draw_bars
    mov eax, DWORD PTR [ebp - 8]
    cmp eax, DWORD PTR [ebp - 24]           # client.right != vp.right?
    jne .Lpsf_draw_bars
    mov eax, DWORD PTR [ebp - 4]
    cmp eax, DWORD PTR [ebp - 20]           # client.bottom != vp.bottom?
    je .Lpsf_leave_cs

.Lpsf_draw_bars:
    push ebx
    call _GetDC@4
    mov esi, eax
    test esi, esi
    je .Lpsf_leave_cs

    # Top bar: (0, 0, client.right, vp.top)
    mov eax, DWORD PTR [ebp - 28]
    test eax, eax
    jle 1f
    push 0x00000042                         # BLACKNESS
    push eax
    push DWORD PTR [ebp - 8]
    push 0
    push 0
    push esi
    call _PatBlt@24
1:
    # Bottom bar: (0, vp.bottom, client.right, client.bottom - vp.bottom)
    mov eax, DWORD PTR [ebp - 4]
    sub eax, DWORD PTR [ebp - 20]
    test eax, eax
    jle 2f
    push 0x00000042
    push eax
    push DWORD PTR [ebp - 8]
    push DWORD PTR [ebp - 20]
    push 0
    push esi
    call _PatBlt@24
2:
    # Left bar: (0, 0, vp.left, client.bottom)
    mov eax, DWORD PTR [ebp - 32]
    test eax, eax
    jle 3f
    push 0x00000042
    push DWORD PTR [ebp - 4]
    push eax
    push 0
    push 0
    push esi
    call _PatBlt@24
3:
    # Right bar: (vp.right, 0, client.right - vp.right, client.bottom)
    mov eax, DWORD PTR [ebp - 8]
    sub eax, DWORD PTR [ebp - 24]
    test eax, eax
    jle 4f
    push 0x00000042
    push DWORD PTR [ebp - 4]
    push eax
    push 0
    push DWORD PTR [ebp - 24]
    push esi
    call _PatBlt@24
4:
    push esi
    push ebx
    call _ReleaseDC@8

.Lpsf_leave_cs:
    lea eax, [_g_csPresent]
    push eax
    call _LeaveCriticalSection@4

.Lpsf_exit:
    pop edi
    pop esi
    pop ebx
    mov esp, ebp
    pop ebp
    ret 8

# ============================================================================
# Hook_PresentWindowedGDI (cdecl, 0 args)
# ============================================================================
_Hook_PresentWindowedGDI:
    cmp DWORD PTR ds:[0x005DCEC4], 0
    jne _Tramp_PresentWindowedGDI

    # Check if dirty rect is empty (-1, -1, -1, -1)
    mov edx, DWORD PTR ds:[0x005DCAF4]      # left
    mov eax, DWORD PTR ds:[0x005DCAF8]      # top
    mov ecx, DWORD PTR ds:[0x005DCAFC]      # right
    push esi
    mov esi, DWORD PTR ds:[0x005DCB00]      # bottom

    push edi
    lea edi, [edx + eax]
    add edi, ecx
    add edi, esi
    cmp edi, -4
    pop edi
    pop esi
    je .Lhpw_ret

    # Clamp dirty globals just like original 0x48AEA9..0x48AEE0
    test edx, edx
    jge 1f
    mov DWORD PTR ds:[0x005DCAF4], 0
1:
    test eax, eax
    jge 2f
    mov DWORD PTR ds:[0x005DCAF8], 0
2:
    cmp ecx, 1024
    jle 3f
    mov DWORD PTR ds:[0x005DCAFC], 1024
3:
    cmp DWORD PTR ds:[0x005DCB00], 576
    jle 4f
    mov DWORD PTR ds:[0x005DCB00], 576
4:
    # Skip if DirectShow movie is currently active
    cmp DWORD PTR ds:[0x005DCFB0], 0
    jne .Lhpw_ret

    push 0                                  # paintBorders = FALSE
    push DWORD PTR ds:[0x005DCEAC]          # g_hWndMain
    call _PresentScaledFrame@8

.Lhpw_ret:
    ret

# ============================================================================
# Hook_MainWndProc (stdcall: HWND hWnd, UINT uMsg, WPARAM wParam, LPARAM lParam)
# Hooked at master jump 0x0046B270 (forwards via [0x00567A44])
# ============================================================================
_Hook_MainWndProc@16:
    mov eax, DWORD PTR [esp + 8]            # uMsg

    # 1) Fix WM_SETCURSOR (0x0020) on non-client resize borders!
    cmp eax, 0x0020
    jne .Lmwp_chk_mmi
    cmp DWORD PTR ds:[0x005DCEC4], 0
    jne .Lmwp_pass
    mov ecx, DWORD PTR [esp + 16]           # lParam
    and ecx, 0xFFFF                         # LOWORD(lParam) = hit-test code
    cmp ecx, 1                              # HTCLIENT == 1
    je .Lmwp_pass
    jmp _DefWindowProcA@16

.Lmwp_chk_mmi:
    # 2) WM_GETMINMAXINFO (0x0024)
    cmp eax, 0x0024
    jne .Lmwp_chk_sizing
    cmp DWORD PTR ds:[0x005DCEC4], 0
    jne .Lmwp_pass

    push ebp
    mov ebp, esp
    sub esp, 8                              # [ebp-4]: frameW, [ebp-8]: frameH
    push esi

    lea eax, [ebp - 8]
    push eax
    lea eax, [ebp - 4]
    push eax
    push DWORD PTR [ebp + 8]                # hWnd
    call _GetWindowFrameDelta@12

    mov esi, DWORD PTR [ebp + 20]           # lParam = MINMAXINFO*
    mov eax, 256
    add eax, DWORD PTR [ebp - 4]
    mov DWORD PTR [esi + 24], eax           # ptMinTrackSize.x = 256 + frameW

    mov eax, 144
    add eax, DWORD PTR [ebp - 8]
    mov DWORD PTR [esi + 28], eax           # ptMinTrackSize.y = 144 + frameH

    mov eax, 3840
    add eax, DWORD PTR [ebp - 4]
    mov DWORD PTR [esi + 32], eax           # ptMaxTrackSize.x = 3840 + frameW

    mov eax, 2160
    add eax, DWORD PTR [ebp - 8]
    mov DWORD PTR [esi + 36], eax           # ptMaxTrackSize.y = 2160 + frameH

    pop esi
    xor eax, eax
    mov esp, ebp
    pop ebp
    ret 16

.Lmwp_chk_sizing:
    # 3) WM_SIZING (0x0214) - Lock client area to exact 16:9 aspect ratio!
    cmp eax, 0x0214
    jne .Lmwp_chk_erase
    cmp DWORD PTR ds:[0x005DCEC4], 0
    jne .Lmwp_pass

    push ebp
    mov ebp, esp
    sub esp, 8                              # [ebp-4]: frameW, [ebp-8]: frameH
    push ebx
    push esi
    push edi

    lea eax, [ebp - 8]
    push eax
    lea eax, [ebp - 4]
    push eax
    push DWORD PTR [ebp + 8]                # hWnd
    call _GetWindowFrameDelta@12

    mov esi, DWORD PTR [ebp + 20]           # RECT* r = (RECT*)lParam
    mov edi, DWORD PTR [ebp + 16]           # edge = wParam (1..8)

    mov ebx, DWORD PTR [esi + 8]
    sub ebx, DWORD PTR [esi]
    sub ebx, DWORD PTR [ebp - 4]            # ebx = proposed cw

    mov ecx, DWORD PTR [esi + 12]
    sub ecx, DWORD PTR [esi + 4]
    sub ecx, DWORD PTR [ebp - 8]            # ecx = proposed ch

    # Check edge type:
    # WMSZ_LEFT=1, WMSZ_RIGHT=2 -> drive from cw
    # WMSZ_TOP=3, WMSZ_BOTTOM=6 -> drive from ch
    # Corners (4, 5, 7, 8) -> orthogonal projection onto (16, 9)
    cmp edi, 1
    je .Lsz_from_w
    cmp edi, 2
    je .Lsz_from_w
    cmp edi, 3
    je .Lsz_from_h
    cmp edi, 6
    je .Lsz_from_h

    # Corner drag: project (cw, ch) onto (16, 9) -> cw = ((cw*16 + ch*9)*16 + 168) / 337
    cmp ebx, 64
    jge 1f
    mov ebx, 64
1:
    cmp ecx, 36
    jge 2f
    mov ecx, 36
2:
    mov eax, ebx
    shl eax, 4                              # cw * 16
    imul edx, ecx, 9                        # ch * 9
    add eax, edx
    shl eax, 4                              # * 16
    add eax, 168
    cdq
    mov ecx, 337
    idiv ecx
    mov ebx, eax                            # projected cw
    jmp .Lsz_from_w

.Lsz_from_h:
    cmp ecx, 144
    jge 1f
    mov ecx, 144
1:
    cmp ecx, 2160
    jle 2f
    mov ecx, 2160
2:
    mov eax, ecx
    shl eax, 4                              # ch * 16
    add eax, 4
    cdq
    mov ebx, 9
    idiv ebx
    mov ebx, eax                            # cw = (ch * 16 + 4) / 9
    jmp .Lsz_apply

.Lsz_from_w:
    cmp ebx, 256
    jge 1f
    mov ebx, 256
1:
    cmp ebx, 3840
    jle 2f
    mov ebx, 3840
2:
    imul eax, ebx, 9
    add eax, 8
    sar eax, 4
    mov ecx, eax                            # ch = (cw * 9 + 8) / 16

.Lsz_apply:
    add ebx, DWORD PTR [ebp - 4]            # targetWinW = cw + frameW
    add ecx, DWORD PTR [ebp - 8]            # targetWinH = ch + frameH

    # Horizontal edge adjustment: left-anchored vs right-anchored
    # Dragging LEFT (1), TOPLEFT (4), BOTTOMLEFT (7) moves r->left; others move r->right
    cmp edi, 1
    je .Lsz_move_left
    cmp edi, 4
    je .Lsz_move_left
    cmp edi, 7
    je .Lsz_move_left

    mov eax, DWORD PTR [esi]
    add eax, ebx
    mov DWORD PTR [esi + 8], eax            # r->right = r->left + targetWinW
    jmp .Lsz_vert

.Lsz_move_left:
    mov eax, DWORD PTR [esi + 8]
    sub eax, ebx
    mov DWORD PTR [esi], eax                # r->left = r->right - targetWinW

.Lsz_vert:
    # Dragging TOP (3), TOPLEFT (4), TOPRIGHT (5) moves r->top; others move r->bottom
    cmp edi, 3
    je .Lsz_move_top
    cmp edi, 4
    je .Lsz_move_top
    cmp edi, 5
    je .Lsz_move_top

    mov eax, DWORD PTR [esi + 4]
    add eax, ecx
    mov DWORD PTR [esi + 12], eax           # r->bottom = r->top + targetWinH
    jmp .Lsz_done

.Lsz_move_top:
    mov eax, DWORD PTR [esi + 12]
    sub eax, ecx
    mov DWORD PTR [esi + 4], eax            # r->top = r->bottom - targetWinH

.Lsz_done:
    mov eax, 1                              # return TRUE
    pop edi
    pop esi
    pop ebx
    mov esp, ebp
    pop ebp
    ret 16

.Lmwp_chk_erase:
    # 4) WM_ERASEBKGND (0x0014) - suppress erase flicker when windowed frame is active
    cmp eax, 0x0014
    jne .Lmwp_chk_size
    cmp DWORD PTR ds:[0x005DCEC4], 0
    jne .Lmwp_pass
    cmp DWORD PTR ds:[0x005DCFB0], 0
    jne .Lmwp_pass
    cmp DWORD PTR ds:[0x005DCC04], 0
    je .Lmwp_pass
    mov eax, 1
    ret 16

.Lmwp_chk_size:
    # 5) WM_SIZE (0x0005) - live redraw & movie resize & save restored size
    cmp eax, 0x0005
    jne .Lmwp_chk_paint
    cmp DWORD PTR ds:[0x005DCEC4], 0
    jne .Lmwp_pass

    push ebp
    mov ebp, esp

    mov eax, DWORD PTR [ebp + 16]           # wParam
    cmp eax, 1                              # SIZE_MINIMIZED
    je .Lmwp_size_forward

    cmp eax, 0                              # SIZE_RESTORED
    jne .Lmwp_size_redraw
    mov ecx, DWORD PTR [ebp + 20]           # lParam
    movzx edx, cx                           # cw = LOWORD(lParam)
    shr ecx, 16                             # ch = HIWORD(lParam)
    cmp edx, 256
    jl .Lmwp_size_redraw
    cmp ecx, 144
    jl .Lmwp_size_redraw
    push ecx
    push edx
    call _UpdateSavedWindowedSize@8

.Lmwp_size_redraw:
    cmp DWORD PTR ds:[0x005DCFB0], 0
    je .Lmwp_size_frame
    # Only resize active video window when movie is actually playing (0x567A2C != 0),
    # never during ReleaseMovie (0x469700) teardown when 0x5DCFB0 is already Released!
    cmp DWORD PTR ds:[0x00567A2C], 0
    je .Lmwp_size_forward
    push DWORD PTR [ebp + 8]
    call _UpdateVideoWindowForHwnd@4
    jmp .Lmwp_size_forward

.Lmwp_size_frame:
    cmp DWORD PTR ds:[0x005DCC04], 0
    je .Lmwp_size_forward
    push 0                                  # bErase = FALSE
    push 0                                  # lpRect = NULL
    push DWORD PTR [ebp + 8]
    call _InvalidateRect@12

    push 1                                  # paintBorders = TRUE
    push DWORD PTR [ebp + 8]
    call _PresentScaledFrame@8

.Lmwp_size_forward:
    push DWORD PTR [ebp + 20]
    push DWORD PTR [ebp + 16]
    push DWORD PTR [ebp + 12]
    push DWORD PTR [ebp + 8]
    call DWORD PTR ds:[0x00567A44]
    mov esp, ebp
    pop ebp
    ret 16

.Lmwp_chk_paint:
    # 6) WM_PAINT (0x000F) - let game validate paint region, then present scaled frame
    cmp eax, 0x000F
    jne .Lmwp_pass
    cmp DWORD PTR ds:[0x005DCEC4], 0
    jne .Lmwp_pass
    cmp DWORD PTR ds:[0x005DCFB0], 0
    jne .Lmwp_pass
    cmp DWORD PTR ds:[0x005DCC04], 0
    je .Lmwp_pass

    push ebp
    mov ebp, esp
    push DWORD PTR [ebp + 20]
    push DWORD PTR [ebp + 16]
    push DWORD PTR [ebp + 12]
    push DWORD PTR [ebp + 8]
    call DWORD PTR ds:[0x00567A44]

    push 1                                  # paintBorders = TRUE
    push DWORD PTR [ebp + 8]
    call _PresentScaledFrame@8

    xor eax, eax
    mov esp, ebp
    pop ebp
    ret 16

.Lmwp_pass:
    jmp DWORD PTR ds:[0x00567A44]

# ============================================================================
# DllMain (stdcall: HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved)
# ============================================================================
.globl _DllMain@12
_DllMain@12:
    push ebp
    mov ebp, esp
    mov eax, DWORD PTR [ebp + 12]           # fdwReason
    cmp eax, 1                              # DLL_PROCESS_ATTACH
    jne .Ldll_check_detach

    push DWORD PTR [ebp + 8]
    call _DisableThreadLibraryCalls@4

    cmp DWORD PTR [_g_csInitDone], 0
    jne 1f
    lea eax, [_g_csPresent]
    push eax
    call _InitializeCriticalSection@4
    mov DWORD PTR [_g_csInitDone], 1
1:
    # Real ddraw.dll is loaded lazily on first export call (outside Loader Lock)
    call _InstallMuramasaHooks
    jmp .Ldll_ret_true

.Ldll_check_detach:
    test eax, eax                           # DLL_PROCESS_DETACH == 0
    jne .Ldll_ret_true
    # If lpvReserved != NULL, process is terminating; let OS clean up fast
    cmp DWORD PTR [ebp + 16], 0
    jne .Ldll_ret_true
    cmp DWORD PTR [_g_csInitDone], 0
    je .Ldll_ret_true
    lea eax, [_g_csPresent]
    push eax
    call _EnterCriticalSection@4
    call _ReleaseD3D9Presenter
    lea eax, [_g_csPresent]
    push eax
    call _LeaveCriticalSection@4

.Ldll_ret_true:
    mov eax, 1
    pop ebp
    ret 12
"""
    (SCRATCH / "ddraw_proxy.s").write_text(asm_code, encoding="ascii")

def build():
    generate_files()
    dlltool = str(BIN / "dlltool.exe")
    as_exe = str(BIN / "as.exe")
    ld_exe = str(BIN / "ld.exe")
    strip_exe = str(BIN / "strip.exe")

    imp_libs = []
    for key in IMPORT_DEFS:
        lib_path = SCRATCH / f"libimp_{key}.a"
        subprocess.check_call([
            dlltool, "-m", "i386", f"--as={as_exe}", "--as-flags=--32",
            "-d", str(SCRATCH / f"imp_{key}.def"),
            "-l", str(lib_path), "-k"
        ])
        imp_libs.append(str(lib_path))

    obj_path = SCRATCH / "ddraw_proxy.o"
    subprocess.check_call([as_exe, "--32", str(SCRATCH / "ddraw_proxy.s"), "-o", str(obj_path)])

    exp_obj = SCRATCH / "ddraw_exp.o"
    subprocess.check_call([
        dlltool, "-m", "i386", f"--as={as_exe}", "--as-flags=--32",
        "-d", str(SCRATCH / "ddraw_out.def"),
        "-e", str(exp_obj)
    ])

    out_dll = SCRATCH / "ddraw.dll"
    subprocess.check_call([
        ld_exe, "-m", "i386pe", "--shared",
        "-e", "_DllMain@12",
        "--enable-stdcall-fixup",
        "-o", str(out_dll),
        str(exp_obj), str(obj_path), *imp_libs
    ])
    subprocess.check_call([strip_exe, "--strip-unneeded", str(out_dll)])
    shutil.copyfile(out_dll, ROOT / "ddraw.dll")
    print(f"Built {out_dll} ({out_dll.stat().st_size} bytes)")

if __name__ == "__main__":
    build()
