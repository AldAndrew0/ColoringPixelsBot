; ==============================================================================
; GDI.AHK — Cattura schermo ultraveloce in RAM via Win32 GDI (BitBlt + GetDIBits)
;
; Elimina le migliaia di chiamate lente a PixelGetColor/PixelSearch durante
; il disegno, permettendo di analizzare l'intero canvas in < 5 millisecondi.
; ==============================================================================

_ClearTip() {
    ToolTip ""
}

ShowTempTip(msg, durationMs := 1500) {
    ToolTip msg
    SetTimer(_ClearTip, -Abs(durationMs))
}

CaptureScreenRegion(x, y, w, h) {
    x := Round(x)
    y := Round(y)
    w := Max(1, Round(w))
    h := Max(1, Round(h))

    hdcScreen := DllCall("user32\GetDC", "Ptr", 0, "Ptr")
    hdcMem    := 0
    hbm       := 0
    hbmOld    := 0
    pixelBuf  := Buffer(w * h * 4, 0)

    try {
        hdcMem := DllCall("gdi32\CreateCompatibleDC", "Ptr", hdcScreen, "Ptr")
        hbm    := DllCall("gdi32\CreateCompatibleBitmap", "Ptr", hdcScreen, "Int", w, "Int", h, "Ptr")
        hbmOld := DllCall("gdi32\SelectObject", "Ptr", hdcMem, "Ptr", hbm, "Ptr")

        ; SRCCOPY = 0x00CC0020
        DllCall("gdi32\BitBlt"
            , "Ptr", hdcMem, "Int", 0, "Int", 0, "Int", w, "Int", h
            , "Ptr", hdcScreen, "Int", x, "Int", y
            , "UInt", 0x00CC0020)

        ; BITMAPINFOHEADER (40 byte) — top-down 32-bit BGRA (biHeight negativo)
        bi := Buffer(40, 0)
        NumPut("UInt",   40, bi,  0) ; biSize
        NumPut("Int",     w, bi,  4) ; biWidth
        NumPut("Int",    -h, bi,  8) ; biHeight (top-down)
        NumPut("UShort",  1, bi, 12) ; biPlanes
        NumPut("UShort", 32, bi, 14) ; biBitCount
        NumPut("UInt",    0, bi, 16) ; biCompression (BI_RGB)

        DllCall("gdi32\GetDIBits"
            , "Ptr", hdcMem, "Ptr", hbm
            , "UInt", 0, "UInt", h
            , "Ptr", pixelBuf, "Ptr", bi
            , "UInt", 0)
    } finally {
        if (hbmOld && hdcMem)
            DllCall("gdi32\SelectObject", "Ptr", hdcMem, "Ptr", hbmOld)
        if (hbm)
            DllCall("gdi32\DeleteObject", "Ptr", hbm)
        if (hdcMem)
            DllCall("gdi32\DeleteDC", "Ptr", hdcMem)
        if (hdcScreen)
            DllCall("user32\ReleaseDC", "Ptr", 0, "Ptr", hdcScreen)
    }

    return { buf: pixelBuf, x: x, y: y, w: w, h: h }
}

SnapGetBrightness(snap, screenX, screenY) {
    lx := Max(0, Min(snap.w - 1, Round(screenX) - snap.x))
    ly := Max(0, Min(snap.h - 1, Round(screenY) - snap.y))
    offset := (ly * snap.w + lx) * 4
    px := NumGet(snap.buf, offset, "UInt")
    return ((px >> 16) & 0xFF) + ((px >> 8) & 0xFF) + (px & 0xFF)
}

; Verifica se una cella (centerX, centerY) è disegnabile campionando 5 punti interni
; (centro + 4 quadranti). Questo evita falsi negativi causati dal testo nero
; del numero stampato al centro di una cella chiara non ancora colorata.
SnapIsCellDrawable(snap, centerX, centerY, cellW, cellH, thresh := 20) {
    if (SnapGetBrightness(snap, centerX, centerY) > thresh)
        return true

    dx := Max(1, cellW * 0.25)
    dy := Max(1, cellH * 0.25)

    if (SnapGetBrightness(snap, centerX - dx, centerY - dy) > thresh)
        return true
    if (SnapGetBrightness(snap, centerX + dx, centerY - dy) > thresh)
        return true
    if (SnapGetBrightness(snap, centerX - dx, centerY + dy) > thresh)
        return true
    if (SnapGetBrightness(snap, centerX + dx, centerY + dy) > thresh)
        return true

    return false
}
