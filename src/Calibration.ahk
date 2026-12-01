; ==============================================================================
; CALIBRATION.AHK — Autocalibrazione GDI con Filtro Anti-Neve / Anti-HUD
;
; Principio:
; 1. Lo sfondo di Coloring Pixels è RGB(20, 20, 20) (somma RGB = 60), mentre le
;    celle del canvas (anche in Dark Mode) hanno somma RGB >= 96 (corpo = 156).
;    Usiamo DRAW_THRESH = 75 per ignorare lo sfondo grigio scuro.
; 2. Per ignorare i fiocchi di neve bianchi (~8x8 px) che cadono sullo sfondo
;    (inclusi quelli a contatto col bordo del canvas), il filtro T-6 punti
;    richiede una struttura solida continua larga >= 24px e profonda >= 30px
;    verso l'interno del canvas.
; 3. Esclude automaticamente il riquadro percentuale in basso a sinistra ("11%")
;    e la barra della palette inferiore (incluso il pupazzo di neve).
; 4. Nasconde automaticamente la finestra di PixelBot così da lasciare visibile
;    esclusivamente il gioco.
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
    Global Calibrato, Edge_Left, Edge_Top, Edge_Right, Edge_Bottom
    Global X_Min, Y_Min, X_Max, Y_Max

    if (!Calibrato)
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

    canvasW := Edge_Right - Edge_Left + 1
    canvasH := Edge_Bottom - Edge_Top + 1
    LabelCalibStatus.Value := "✅ Calibrato (" canvasW "×" canvasH " px)"
    LabelPos1.Value := "Cella 1 (↖):   X=" X_Min "   Y=" Y_Min
    LabelPos2.Value := "Cella Fine (↘): X=" X_Max "   Y=" Y_Max
}

ResetCal() {
    Global Calibrato, on
    if (on)
        return

    Calibrato := false
    LabelCalibStatus.Value := "⚠️ Non calibrato (premi F5 o Avvia)"
    LabelPos1.Value := "Cella 1 (↖):   non calibrato"
    LabelPos2.Value := "Cella Fine (↘): non calibrato"
    SoundBeep 800, 100
    ShowTempTip("🔄 Reset calibrazione effettuato!", 1000)
}

_IsPxCanvas(snap, x, y) {
    return SnapGetBrightness(snap, x, y) > DRAW_THRESH
}

; Verifica che (x, y) appartenga al bordo SUPERIORE del canvas e non a un fiocco di neve
_IsTopCanvasEdge(snap, x, y) {
    return _IsPxCanvas(snap, x, y)
        && _IsPxCanvas(snap, x - 12, y)
        && _IsPxCanvas(snap, x + 12, y)
        && _IsPxCanvas(snap, x, y + 15)
        && _IsPxCanvas(snap, x, y + 30)
        && _IsPxCanvas(snap, x - 12, y + 20)
}

; Verifica che (x, y) appartenga al bordo INFERIORE del canvas e non a un fiocco di neve
_IsBottomCanvasEdge(snap, x, y) {
    return _IsPxCanvas(snap, x, y)
        && _IsPxCanvas(snap, x - 12, y)
        && _IsPxCanvas(snap, x + 12, y)
        && _IsPxCanvas(snap, x, y - 15)
        && _IsPxCanvas(snap, x, y - 30)
        && _IsPxCanvas(snap, x - 12, y - 20)
}

; Verifica che (x, y) appartenga al bordo SINISTRO del canvas e non a un fiocco di neve
_IsLeftCanvasEdge(snap, x, y) {
    return _IsPxCanvas(snap, x, y)
        && _IsPxCanvas(snap, x, y - 12)
        && _IsPxCanvas(snap, x, y + 12)
        && _IsPxCanvas(snap, x + 15, y)
        && _IsPxCanvas(snap, x + 30, y)
        && _IsPxCanvas(snap, x + 20, y - 12)
}

; Verifica che (x, y) appartenga al bordo DESTRO del canvas e non a un fiocco di neve
_IsRightCanvasEdge(snap, x, y) {
    return _IsPxCanvas(snap, x, y)
        && _IsPxCanvas(snap, x, y - 12)
        && _IsPxCanvas(snap, x, y + 12)
        && _IsPxCanvas(snap, x - 15, y)
        && _IsPxCanvas(snap, x - 30, y)
        && _IsPxCanvas(snap, x - 20, y - 12)
}

AutoCalibrate(silentSuccess := false) {
    Global Edge_Left, Edge_Top, Edge_Right, Edge_Bottom
    Global X_Min, Y_Min, X_Max, Y_Max, Calibrato, IsWaiting, on
    if (IsWaiting || on)
        return false

    IsWaiting := true
    try {
        if !WinExist(GAME_WIN) {
            SoundBeep 200, 300
            ShowTempTip("❌ Finestra '" GAME_WIN "' non trovata!`nApri Coloring Pixels e carica un livello.", 3000)
            return false
        }

        ; Nasconde la finestra del bot così da vedere solo il gioco
        MainGui.Hide()
        ToolTip ""
        try WinActivate(GAME_WIN)
        Sleep 90

        ; Area client reale della finestra di gioco
        WinGetClientPos(&CX, &CY, &CW, &CH, GAME_WIN)
        if (CW < 200 || CH < 200) {
            SoundBeep 200, 300
            ShowTempTip("❌ Finestra del gioco minimizzata o troppo piccola!", 2500)
            return false
        }

        ; Margini per escludere bordi esterni e la barra inferiore (palette + pupazzo di neve ~17% di CH)
        marginSide := Max(20, Round(CW * 0.02))
        marginTop  := Max(20, Round(CH * 0.03))
        marginBot  := Max(170, Round(CH * 0.175))

        SL := CX + marginSide
        SR := CX + CW - marginSide
        ST := CY + marginTop
        SB := CY + CH - marginBot

        ; Riquadro "11%" in basso a sinistra da ignorare
        hudLeftMaxX := CX + Round(CW * 0.10)
        hudLeftMinY := CY + Round(CH * 0.72)

        if (SR - SL < 100 || SB - ST < 100) {
            SoundBeep 200, 300
            ShowTempTip("❌ Area di ricerca non valida!", 2500)
            return false
        }

        snap := CaptureScreenRegion(SL, ST, SR - SL + 1, SB - ST + 1)
        step := 3

        ; --- 1. Trova Top (Y_Min) ---
        Found_YMin := -1
        y := ST
        while (y <= SB - 35) {
            x := SL + 25
            while (x <= SR - 25) {
                if !(x < hudLeftMaxX && y > hudLeftMinY) {
                    if _IsTopCanvasEdge(snap, x, y) {
                        Found_YMin := y
                        break 2
                    }
                }
                x += step
            }
            y += step
        }

        if (Found_YMin == -1) {
            SoundBeep 200, 300
            ShowTempTip("❌ Canvas non trovato!`nAssicurati che il livello sia visibile sullo schermo.", 3000)
            return false
        }

        ; Raffinamento al singolo pixel per Top
        yRefineStart := Max(ST, Found_YMin - step)
        y := yRefineStart
        while (y < Found_YMin) {
            x := SL + 25
            while (x <= SR - 25) {
                if !(x < hudLeftMaxX && y > hudLeftMinY) {
                    if _IsTopCanvasEdge(snap, x, y) {
                        Found_YMin := y
                        break 2
                    }
                }
                x += 2
            }
            y += 1
        }

        ; --- 2. Trova Bottom (Y_Max) ---
        Found_YMax := -1
        y := SB
        while (y >= Found_YMin + 35) {
            x := SL + 25
            while (x <= SR - 25) {
                if !(x < hudLeftMaxX && y > hudLeftMinY) {
                    if _IsBottomCanvasEdge(snap, x, y) {
                        Found_YMax := y
                        break 2
                    }
                }
                x += step
            }
            y -= step
        }

        if (Found_YMax != -1) {
            yRefineEnd := Min(SB, Found_YMax + step)
            y := yRefineEnd
            while (y > Found_YMax) {
                x := SL + 25
                while (x <= SR - 25) {
                    if !(x < hudLeftMaxX && y > hudLeftMinY) {
                        if _IsBottomCanvasEdge(snap, x, y) {
                            Found_YMax := y
                            break 2
                        }
                    }
                    x += 2
                }
                y -= 1
            }
        }

        if (Found_YMax == -1 || (Found_YMax - Found_YMin) < 40) {
            SoundBeep 200, 300
            ShowTempTip("❌ Autocalibrazione verticale fallita!", 3000)
            return false
        }

        ; --- 3. Trova Left (X_Min) ---
        Found_XMin := -1
        x := SL
        while (x <= SR - 35) {
            y := Found_YMin + 20
            while (y <= Found_YMax - 20) {
                if !(x < hudLeftMaxX && y > hudLeftMinY) {
                    if _IsLeftCanvasEdge(snap, x, y) {
                        Found_XMin := x
                        break 2
                    }
                }
                y += step
            }
            x += step
        }

        if (Found_XMin != -1) {
            xRefineStart := Max(SL, Found_XMin - step)
            x := xRefineStart
            while (x < Found_XMin) {
                y := Found_YMin + 20
                while (y <= Found_YMax - 20) {
                    if !(x < hudLeftMaxX && y > hudLeftMinY) {
                        if _IsLeftCanvasEdge(snap, x, y) {
                            Found_XMin := x
                            break 2
                        }
                    }
                    y += 2
                }
                x += 1
            }
        }

        ; --- 4. Trova Right (X_Max) ---
        Found_XMax := -1
        x := SR
        while (x >= Found_XMin + 35) {
            y := Found_YMin + 20
            while (y <= Found_YMax - 20) {
                if _IsRightCanvasEdge(snap, x, y) {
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
                y := Found_YMin + 20
                while (y <= Found_YMax - 20) {
                    if _IsRightCanvasEdge(snap, x, y) {
                        Found_XMax := x
                        break 2
                    }
                    y += 2
                }
                x -= 1
            }
        }

        ; --- 5. Validazione finale ---
        if (Found_XMin == -1 || Found_XMax == -1 || (Found_XMax - Found_XMin) < 40) {
            SoundBeep 200, 300
            ShowTempTip("❌ Autocalibrazione orizzontale fallita!", 3000)
            return false
        }

        ; --- 6. Salva bordi esterni e calcola centri cella ---
        Edge_Left   := Found_XMin
        Edge_Top    := Found_YMin
        Edge_Right  := Found_XMax
        Edge_Bottom := Found_YMax
        Calibrato   := true

        SyncAutoCentersWithGrid()

        if (!silentSuccess) {
            SoundBeep 1200, 100
            SoundBeep 1600, 180
            canvasW := Edge_Right - Edge_Left + 1
            canvasH := Edge_Bottom - Edge_Top + 1
            ShowTempTip("✅ AutoCalibrazione OK (" canvasW "×" canvasH " px)!`nBordi: [" Edge_Left "," Edge_Top "] → [" Edge_Right "," Edge_Bottom "]`nPremi " HK_Start " per avviare  •  F4 per mostrare il menu", 3500)
        }
        return true
    } finally {
        IsWaiting := false
    }
}
