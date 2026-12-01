; ==============================================================================
; CALIBRATION.AHK — Registrazione manuale e automatica con geometria Centro-Cella
; ==============================================================================

ParseGridDimensions(&cols, &rows) {
    raw := Trim(GridEdit.Value)
    if RegExMatch(raw, "i)^\s*(\d+)\s*[x×]\s*(\d+)\s*$", &m) {
        cols := Integer(m[1])
        rows := Integer(m[2])
        return (cols >= 2 && rows >= 2)
    }
    cols := 0
    rows := 0
    return false
}

; Ricalcola i centri della prima e ultima cella a partire dai bordi esterni
; rilevati da AutoCalibrate, così che i click cadano sempre al centro esatto
; di ogni cella e non sul filo esterno di 1px del bordo.
SyncAutoCentersWithGrid() {
    Global CalibMode, Edge_Left, Edge_Top, Edge_Right, Edge_Bottom
    Global X_Min, Y_Min, X_Max, Y_Max

    if (CalibMode != "auto")
        return

    cols := 0, rows := 0
    if ParseGridDimensions(&cols, &rows) {
        cellW := (Edge_Right - Edge_Left) / cols
        cellH := (Edge_Bottom - Edge_Top) / rows
        X_Min := Round(Edge_Left   + cellW * 0.5)
        Y_Min := Round(Edge_Top    + cellH * 0.5)
        X_Max := Round(Edge_Right  - cellW * 0.5)
        Y_Max := Round(Edge_Bottom - cellH * 0.5)
    } else {
        X_Min := Edge_Left
        Y_Min := Edge_Top
        X_Max := Edge_Right
        Y_Max := Edge_Bottom
    }

    if (X_Max <= X_Min)
        X_Max := X_Min + 1
    if (Y_Max <= Y_Min)
        Y_Max := Y_Min + 1

    LabelPos1.Value := "Angolo 1 (↖):  X=" X_Min "  Y=" Y_Min " (Auto)"
    LabelPos2.Value := "Angolo 2 (↘):  X=" X_Max "  Y=" Y_Max " (Auto)"
}

_FinalizeManualCalib() {
    Global X_Min, Y_Min, X_Max, Y_Max, HasPos1, HasPos2, Calibrato, CalibMode
    if (HasPos1 && HasPos2) {
        ; Normalizza automaticamente se l'utente ha cliccato gli angoli invertiti
        if (X_Min > X_Max) {
            tmp := X_Min, X_Min := X_Max, X_Max := tmp
        }
        if (Y_Min > Y_Max) {
            tmp := Y_Min, Y_Min := Y_Max, Y_Max := tmp
        }
        CalibMode := "manual"
        Calibrato := (X_Max > X_Min && Y_Max > Y_Min)
        LabelPos1.Value := "Angolo 1 (↖):  X=" X_Min "  Y=" Y_Min
        LabelPos2.Value := "Angolo 2 (↘):  X=" X_Max "  Y=" Y_Max
    }
}

SetPos1() {
    Global X_Min, Y_Min, HasPos1, IsWaiting, on
    if (IsWaiting || on)
        return

    IsWaiting := true
    try {
        SoundBeep 500, 150
        ToolTip ">> Fai CLICK SINISTRO sul centro della cella IN ALTO A SINISTRA <<"
        KeyWait "LButton"
        if !KeyWait("LButton", "D T10") {
            SoundBeep 200, 300
            ShowTempTip("⏱️ Tempo scaduto!", 1500)
            return
        }
        MouseGetPos &X_Min, &Y_Min
        HasPos1 := true
        LabelPos1.Value := "Angolo 1 (↖):  X=" X_Min "  Y=" Y_Min
        _FinalizeManualCalib()
        SoundBeep 1000, 150
        ShowTempTip("✅ Angolo 1 registrato!", 1000)
    } finally {
        IsWaiting := false
    }
}

SetPos2() {
    Global X_Max, Y_Max, HasPos2, IsWaiting, on
    if (IsWaiting || on)
        return

    IsWaiting := true
    try {
        SoundBeep 500, 150
        ToolTip ">> Fai CLICK SINISTRO sul centro della cella IN BASSO A DESTRA <<"
        KeyWait "LButton"
        if !KeyWait("LButton", "D T10") {
            SoundBeep 200, 300
            ShowTempTip("⏱️ Tempo scaduto!", 1500)
            return
        }
        MouseGetPos &X_Max, &Y_Max
        HasPos2 := true
        LabelPos2.Value := "Angolo 2 (↘):  X=" X_Max "  Y=" Y_Max
        _FinalizeManualCalib()
        SoundBeep 1000, 150
        ShowTempTip("✅ Angolo 2 registrato!", 1000)
    } finally {
        IsWaiting := false
    }
}

ResetCal() {
    Global Calibrato, CalibMode, HasPos1, HasPos2, on
    if (on)
        return

    Calibrato := false
    CalibMode := "none"
    HasPos1   := false
    HasPos2   := false
    LabelPos1.Value := "Angolo 1 (↖):  non registrato"
    LabelPos2.Value := "Angolo 2 (↘):  non registrato"
    SoundBeep 800, 100
    ShowTempTip("🔄 Reset calibrazione effettuato!", 1000)
}

; ==============================================================================
; AUTOCALIBRATE — Rileva automaticamente i bordi del canvas in RAM via GDI
;
; 1. Nasconde temporaneamente la GUI di PixelBot (+AlwaysOnTop) così che non
;    venga mai rilevata per errore come parte del canvas.
; 2. Usa WinGetClientPos per ottenere l'area client esatta indipendentemente
;    dallo scaling DPI, dai bordi finestra di Windows o dal fullscreen.
; 3. Cattura un singolo snapshot GDI in memoria (< 5 ms) e individua i 4 bordi.
; 4. Calcola automaticamente i centri della prima e dell'ultima cella.
; ==============================================================================
AutoCalibrate() {
    Global Edge_Left, Edge_Top, Edge_Right, Edge_Bottom
    Global HasPos1, HasPos2, CalibMode, Calibrato, IsWaiting, on
    if (IsWaiting || on)
        return

    IsWaiting := true
    guiWasVisible := false
    try {
        if !WinExist(GAME_WIN) {
            SoundBeep 200, 300
            ShowTempTip("❌ Finestra '" GAME_WIN "' non trovata!`nApri il gioco e carica un livello.", 3000)
            return
        }

        ; Nascondi temporaneamente la GUI del bot e rimuovi ToolTip prima dello snapshot
        if WinExist("ahk_id " MainGui.Hwnd) {
            guiWasVisible := true
            MainGui.Hide()
        }
        ToolTip ""
        try WinActivate(GAME_WIN)
        Sleep 80

        ; Area client reale della finestra di gioco (esclude title bar e bordi OS)
        WinGetClientPos(&CX, &CY, &CW, &CH, GAME_WIN)
        if (CW < 100 || CH < 100) {
            SoundBeep 200, 300
            ShowTempTip("❌ Finestra del gioco minimizzata o troppo piccola!", 2500)
            return
        }

        ; Margini proporzionali alla risoluzione per escludere HUD superiore e palette inferiore
        marginSide := Max(8, Round(CW * 0.02))
        marginTop  := Max(24, Round(CH * 0.06))
        marginBot  := Max(115, Round(CH * 0.135))

        SL := CX + marginSide
        SR := CX + CW - marginSide
        ST := CY + marginTop
        SB := CY + CH - marginBot

        if (SR <= SL || SB <= ST) {
            SoundBeep 200, 300
            ShowTempTip("❌ Area di ricerca non valida!", 2500)
            return
        }

        snap := CaptureScreenRegion(SL, ST, SR - SL + 1, SB - ST + 1)
        step := 3

        ; --- 1. Trova Top (Y_Min) ---
        Found_YMin := -1
        y := ST
        while (y <= SB) {
            x := SL
            while (x <= SR) {
                if (SnapGetBrightness(snap, x, y) > DRAW_THRESH) {
                    Found_YMin := y
                    break 2
                }
                x += step
            }
            y += step
        }

        if (Found_YMin == -1) {
            SoundBeep 200, 300
            ShowTempTip("❌ Canvas non trovato!`nAssicurati che un livello sia aperto sullo sfondo nero.", 3000)
            return
        }

        ; Raffinamento 1px per Top
        yRefineStart := Max(ST, Found_YMin - step)
        y := yRefineStart
        while (y < Found_YMin) {
            x := SL
            while (x <= SR) {
                if (SnapGetBrightness(snap, x, y) > DRAW_THRESH) {
                    Found_YMin := y
                    break 2
                }
                x += 1
            }
            y += 1
        }

        ; --- 2. Trova Bottom (Y_Max) ---
        Found_YMax := -1
        y := SB
        while (y >= Found_YMin) {
            x := SL
            while (x <= SR) {
                if (SnapGetBrightness(snap, x, y) > DRAW_THRESH) {
                    Found_YMax := y
                    break 2
                }
                x += step
            }
            y -= step
        }
        if (Found_YMax != -1) {
            yRefineEnd := Min(SB, Found_YMax + step)
            y := yRefineEnd
            while (y > Found_YMax) {
                x := SL
                while (x <= SR) {
                    if (SnapGetBrightness(snap, x, y) > DRAW_THRESH) {
                        Found_YMax := y
                        break 2
                    }
                    x += 1
                }
                y -= 1
            }
        }

        ; --- 3. Trova Left (X_Min) ---
        Found_XMin := -1
        x := SL
        while (x <= SR) {
            y := Found_YMin
            while (y <= Found_YMax) {
                if (SnapGetBrightness(snap, x, y) > DRAW_THRESH) {
                    Found_XMin := x
                    break 2
                }
                y += step
            }
            x += step
        }
        if (Found_XMin != -1) {
            xRefineStart := Max(SL, Found_XMin - step)
            x := xRefineStart
            while (x < Found_XMin) {
                y := Found_YMin
                while (y <= Found_YMax) {
                    if (SnapGetBrightness(snap, x, y) > DRAW_THRESH) {
                        Found_XMin := x
                        break 2
                    }
                    y += 1
                }
                x += 1
            }
        }

        ; --- 4. Trova Right (X_Max) ---
        Found_XMax := -1
        x := SR
        while (x >= Found_XMin) {
            y := Found_YMin
            while (y <= Found_YMax) {
                if (SnapGetBrightness(snap, x, y) > DRAW_THRESH) {
                    Found_XMax := x
                    break 2
                }
                y += step
            }
            x -= step
        }
        if (Found_XMax != -1) {
            xRefineEnd := Min(SR, Found_XMax + step)
            x := xRefineEnd
            while (x > Found_XMax) {
                y := Found_YMin
                while (y <= Found_YMax) {
                    if (SnapGetBrightness(snap, x, y) > DRAW_THRESH) {
                        Found_XMax := x
                        break 2
                    }
                    y += 1
                }
                x -= 1
            }
        }

        ; --- 5. Validazione ---
        if (Found_XMin == -1 || Found_XMax == -1 || Found_YMax == -1
            || (Found_XMax - Found_XMin) < 10 || (Found_YMax - Found_YMin) < 10) {
            SoundBeep 200, 300
            ShowTempTip("❌ Autocalibrazione fallita!`nVerifica che il livello sia ben visibile.", 3000)
            return
        }

        ; --- 6. Salva bordi esterni e calcola centri cella ---
        Edge_Left   := Found_XMin
        Edge_Top    := Found_YMin
        Edge_Right  := Found_XMax
        Edge_Bottom := Found_YMax
        HasPos1     := true
        HasPos2     := true
        CalibMode   := "auto"
        Calibrato   := true

        SyncAutoCentersWithGrid()

        SoundBeep 1200, 100
        SoundBeep 1600, 180
        ShowTempTip("✅ AutoCalibrazione OK!`nCentro Cella 1: X=" X_Min " Y=" Y_Min "`nCentro Cella Fine: X=" X_Max " Y=" Y_Max, 3000)
    } finally {
        if (guiWasVisible)
            MainGui.Show("NoActivate")
        IsWaiting := false
    }
}
