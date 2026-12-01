; ==============================================================================
; BOT.AHK — Motore v26.5.0 con Pre-Scansione Matrice 2D in RAM via GDI
;
; Innovazioni rispetto alle versioni precedenti:
; 1. Pre-scansione GDI unica (< 10 ms) prima del loop colori: costruisce la
;    matrice booleana GridMap[r][c] e i segmenti contigui RowSegments[r].
; 2. ZERO chiamate PixelGetColor durante il disegno (nessun rallentamento DWM)
;    e nessun conflitto con le celle già colorate di nero durante la partita.
; 3. Ciclo 1 a segmenti completi: nessuna riga viene saltata per errore su
;    forme sottili o decentrate, e Direzione si inverte solo sulle righe attive.
; 4. Protezione finestra attiva e Stop istantaneo non bloccante (tasto Start o Esc).
; 5. Cambio colore configurabile a fine passata (Auto, Rotellina, Freccia DX).
; ==============================================================================

EmergencyStop() {
    Global on
    if (on) {
        on := false
        Click "Up"
        ProgressBar.Value   := 0
        LabelProgress.Value := "🛑 Fermato (ESC)"
        SoundBeep 400, 150
        ShowTempTip("🛑 STOP DI EMERGENZA", 1200)
    }
}

_CheckSafetyGuard(requireGameWindow) {
    Global on
    if (!on)
        return false
    if (requireGameWindow && !WinActive(GAME_WIN)) {
        on := false
        Click "Up"
        ProgressBar.Value   := 0
        LabelProgress.Value := "⚠️ Pausa: finestra persa"
        SoundBeep 300, 250
        ShowTempTip("⚠️ Bot fermato: la finestra di Coloring Pixels non è più in primo piano!", 3000)
        return false
    }
    return true
}

_AdvanceToNextColor(mode) {
    if (mode == "Rotellina Giù") {
        Send "{WheelDown}"
        Sleep 35
    } else if (mode == "Rotellina Su") {
        Send "{WheelUp}"
        Sleep 35
    } else if (mode == "Freccia Destra") {
        Send "{Right}"
        Sleep 35
    }
}

; Costruisce in memoria la mappa 2D delle celle disegnabili e i segmenti orizzontali
_BuildDrawableGrid(Colonne, Righe, Passo_X, Passo_Y, &GridMap, &RowSegments) {
    Global X_Min, Y_Min, X_Max, Y_Max

    padX := Max(4, Ceil(Passo_X))
    padY := Max(4, Ceil(Passo_Y))
    capX := X_Min - padX
    capY := Y_Min - padY
    capW := (X_Max - X_Min) + padX * 2 + 1
    capH := (Y_Max - Y_Min) + padY * 2 + 1

    ; Nasconde brevemente la GUI solo se si sovrappone all'area di cattura
    guiHid := false
    if WinExist("ahk_id " MainGui.Hwnd) {
        WinGetPos(&gx, &gy, &gw, &gh, "ahk_id " MainGui.Hwnd)
        if !(gx + gw < capX || gx > capX + capW || gy + gh < capY || gy > capY + capH) {
            guiHid := true
            MainGui.Hide()
            Sleep 45
        }
    }

    snap := CaptureScreenRegion(capX, capY, capW, capH)

    if (guiHid)
        MainGui.Show("NoActivate")

    GridMap     := []
    RowSegments := []
    totalDrawable := 0

    Loop Righe {
        r := A_Index
        yCur := (r == Righe) ? Y_Max : Y_Min + ((r - 1) * Passo_Y)
        rowArr := []
        segs   := []
        inSeg  := false
        segStart := 1

        Loop Colonne {
            c := A_Index
            xCur := (c == Colonne) ? X_Max : X_Min + ((c - 1) * Passo_X)
            drawable := SnapIsCellDrawable(snap, xCur, yCur, Passo_X, Passo_Y, DRAW_THRESH)
            rowArr.Push(drawable)

            if (drawable) {
                totalDrawable += 1
                if (!inSeg) {
                    inSeg := true
                    segStart := c
                }
            } else if (inSeg) {
                segs.Push({ c1: segStart, c2: c - 1 })
                inSeg := false
            }
        }
        if (inSeg)
            segs.Push({ c1: segStart, c2: Colonne })

        GridMap.Push(rowArr)
        RowSegments.Push(segs)
    }

    ; Fallback di sicurezza: se per qualche motivo il livello era completamente scuro,
    ; abilita tutte le celle per non bloccare il disegno
    if (totalDrawable == 0) {
        GridMap     := []
        RowSegments := []
        Loop Righe {
            rowArr := []
            Loop Colonne
                rowArr.Push(true)
            GridMap.Push(rowArr)
            RowSegments.Push([{ c1: 1, c2: Colonne }])
        }
    }
}

StartBot() {
    Global on, X_Min, Y_Min, X_Max, Y_Max, Calibrato, CalibMode, IsWaiting
    if (IsWaiting)
        return

    ; --- STOP ISTANTANEO NON BLOCCANTE ---
    if (on) {
        on := false
        Click "Up"
        ProgressBar.Value   := 0
        LabelProgress.Value := "🛑 Fermato"
        SoundBeep 400, 150
        ShowTempTip("🛑 BOT FERMATO", 1000)
        return
    }

    if (!Calibrato) {
        SoundBeep 200, 300
        ShowTempTip("❌ ERRORE: Calibra prima il canvas (F5 o F1/F2)!", 2000)
        return
    }

    ; --- Validazione rigorosa input Griglia e Colori ---
    Colonne := 0, Righe := 0
    if !ParseGridDimensions(&Colonne, &Righe) {
        SoundBeep 200, 300
        ShowTempTip("❌ Griglia non valida! Usa il formato NxM (es. 32x32 o 50x30, min 2x2).", 2000)
        return
    }

    rawColors := Trim(ColoriEdit.Value)
    if !IsInteger(rawColors) || Integer(rawColors) < 1 {
        SoundBeep 200, 300
        ShowTempTip("❌ Numero di colori non valido! Inserisci un intero >= 1.", 2000)
        return
    }
    NumColori := Integer(rawColors)

    ; Salva automaticamente le impostazioni correnti su INI
    SaveSettingsOnly()

    ; Se calibrato con AutoCalibra, riallinea i centri cella alle dimensioni attuali della griglia
    if (CalibMode == "auto")
        SyncAutoCentersWithGrid()

    Passo_X := (X_Max - X_Min) / (Colonne - 1)
    Passo_Y := (Y_Max - Y_Min) / (Righe - 1)

    ; --- Mappa velocità → parametri interni ---
    SelectedSpeed := SpeedDropdown.Text
    ModuloVal := 4, SleepVal := 1, BordoVal := 1
    if (SelectedSpeed == "0.50x (Lento)") {
        ModuloVal := 1, SleepVal := 4, BordoVal := 5
    } else if (SelectedSpeed == "0.75x") {
        ModuloVal := 2, SleepVal := 1, BordoVal := 2
    } else if (SelectedSpeed == "1.0x (Originale)") {
        ModuloVal := 4, SleepVal := 1, BordoVal := 1
    } else if (SelectedSpeed == "1.25x") {
        ModuloVal := 8, SleepVal := 1, BordoVal := 0
    } else if (SelectedSpeed == "1.50x") {
        ModuloVal := 15, SleepVal := 1, BordoVal := 0
    } else if (SelectedSpeed == "2.0x") {
        ModuloVal := 30, SleepVal := 1, BordoVal := 0
    } else if (SelectedSpeed == "3.0x (Max)") {
        ModuloVal := 0, SleepVal := 0, BordoVal := 0
    }

    ColorSwitchMode := ColorSwitchDropdown.Text

    ; Attiva la finestra di gioco se presente e abilita il guard di sicurezza
    requireGameWin := false
    if WinExist(GAME_WIN) {
        try WinActivate(GAME_WIN)
        Sleep 40
        requireGameWin := WinActive(GAME_WIN) != 0
    }

    ; --- Pre-scansione GDI unica della griglia prima di iniziare a colorare ---
    LabelProgress.Value := "🔍 Analisi griglia GDI..."
    GridMap := [], RowSegments := []
    _BuildDrawableGrid(Colonne, Righe, Passo_X, Passo_Y, &GridMap, &RowSegments)

    ; Pre-calcola gli indici delle colonne e righe di bordo (Ciclo 2 e 3)
    BorderColCount := Min(4, Colonne // 2)
    BordiColArray  := []
    Loop BorderColCount
        BordiColArray.Push(A_Index)
    Loop BorderColCount
        BordiColArray.Push(Colonne - A_Index + 1)

    BorderRowCount  := Min(4, Righe // 2)
    BordiRigheArray := []
    Loop BorderRowCount
        BordiRigheArray.Push(A_Index)
    Loop BorderRowCount
        BordiRigheArray.Push(Righe - A_Index + 1)

    on := true

    Loop NumColori {
        if !_CheckSafetyGuard(requireGameWin)
            break

        Colore_Attuale := A_Index
        ProgressBar.Value   := Round((Colore_Attuale - 1) / NumColori * 100)
        LabelProgress.Value := "🎨 Colore " Colore_Attuale " / " NumColori
        ToolTip "🎨 COLORANDO: " Colore_Attuale "/" NumColori " (ESC o " HK_Start " per fermare)"

        Direzione := 1
        InDrag    := false

        ; ────────────────────────────────────────────────────────────────
        ; CICLO 1: Riempimento orizzontale a serpentina sui segmenti GDI
        ; ────────────────────────────────────────────────────────────────
        Loop Righe {
            if !_CheckSafetyGuard(requireGameWin)
                break

            r    := A_Index
            segs := RowSegments[r]
            if (segs.Length == 0)
                continue

            Y_Cur := Round((r == Righe) ? Y_Max : Y_Min + ((r - 1) * Passo_Y))

            if (Direzione == 1) {
                ; Da sinistra a destra attraverso tutti i segmenti disegnabili della riga
                For seg in segs {
                    if !_CheckSafetyGuard(requireGameWin)
                        break
                    cStart := seg.c1
                    cEnd   := seg.c2
                    xStart := Round((cStart == Colonne) ? X_Max : X_Min + ((cStart - 1) * Passo_X))

                    MouseMove xStart, Y_Cur, 0
                    if (!InDrag) {
                        Click "Down"
                        InDrag := true
                    }

                    stepCount := cEnd - cStart + 1
                    Loop stepCount {
                        if (!on)
                            break
                        c := cStart + A_Index - 1
                        X_Cur := Round((c == Colonne) ? X_Max : X_Min + ((c - 1) * Passo_X))
                        MouseMove X_Cur, Y_Cur, 0
                        if (ModuloVal > 0 && Mod(A_Index, ModuloVal) == 0)
                            Sleep SleepVal
                    }

                    ; Se ci sono altri segmenti separati da buchi neri sulla stessa riga, alza il click
                    if (segs.Length > 1) {
                        Click "Up"
                        InDrag := false
                    }
                }
            } else {
                ; Da destra a sinistra attraverso i segmenti in ordine inverso
                idx := segs.Length
                while (idx >= 1) {
                    if !_CheckSafetyGuard(requireGameWin)
                        break
                    seg    := segs[idx]
                    cStart := seg.c2
                    cEnd   := seg.c1
                    xStart := Round((cStart == 1) ? X_Min : X_Min + ((cStart - 1) * Passo_X))

                    MouseMove xStart, Y_Cur, 0
                    if (!InDrag) {
                        Click "Down"
                        InDrag := true
                    }

                    stepCount := cStart - cEnd + 1
                    Loop stepCount {
                        if (!on)
                            break
                        c := cStart - A_Index + 1
                        X_Cur := Round((c == 1) ? X_Min : X_Min + ((c - 1) * Passo_X))
                        MouseMove X_Cur, Y_Cur, 0
                        if (ModuloVal > 0 && Mod(A_Index, ModuloVal) == 0)
                            Sleep SleepVal
                    }

                    if (segs.Length > 1) {
                        Click "Up"
                        InDrag := false
                    }
                    idx -= 1
                }
            }

            Sleep 15
            Direzione := -Direzione
        }

        if (InDrag) {
            Click "Up"
            InDrag := false
        }

        if !_CheckSafetyGuard(requireGameWin)
            break

        ; ────────────────────────────────────────────────────────────────
        ; CICLO 2: Rifinitura bordi VERTICALI (colonne SX e DX) da GridMap
        ; ────────────────────────────────────────────────────────────────
        For cIdx, Col_Bordo in BordiColArray {
            if !_CheckSafetyGuard(requireGameWin)
                break

            X_Cur  := Round((Col_Bordo == Colonne) ? X_Max : X_Min + ((Col_Bordo - 1) * Passo_X))
            InDrag := false
            goDown := (Mod(cIdx, 2) == 1)

            Loop Righe {
                if (!on) {
                    if (InDrag)
                        Click "Up"
                    break
                }

                r := goDown ? A_Index : (Righe - A_Index + 1)
                Y_Cur := Round((r == Righe) ? Y_Max : Y_Min + ((r - 1) * Passo_Y))

                if (GridMap[r][Col_Bordo]) {
                    MouseMove X_Cur, Y_Cur, 0
                    if (!InDrag) {
                        Click "Down"
                        InDrag := true
                    }
                    if (BordoVal > 0)
                        Sleep BordoVal
                } else if (InDrag) {
                    Click "Up"
                    InDrag := false
                }
            }
            if (InDrag) {
                Click "Up"
                InDrag := false
            }
        }

        if !_CheckSafetyGuard(requireGameWin)
            break

        ; ────────────────────────────────────────────────────────────────
        ; CICLO 3: Rifinitura bordi ORIZZONTALI (righe TOP e BOTTOM) da GridMap
        ; ────────────────────────────────────────────────────────────────
        For rIdx, Riga_Bordo in BordiRigheArray {
            if !_CheckSafetyGuard(requireGameWin)
                break

            Y_Cur   := Round((Riga_Bordo == Righe) ? Y_Max : Y_Min + ((Riga_Bordo - 1) * Passo_Y))
            InDrag  := false
            goRight := (Mod(rIdx, 2) == 1)
            rowArr  := GridMap[Riga_Bordo]

            Loop Colonne {
                if (!on) {
                    if (InDrag)
                        Click "Up"
                    break
                }

                c := goRight ? A_Index : (Colonne - A_Index + 1)
                X_Cur := Round((c == Colonne) ? X_Max : X_Min + ((c - 1) * Passo_X))

                if (rowArr[c]) {
                    MouseMove X_Cur, Y_Cur, 0
                    if (!InDrag) {
                        Click "Down"
                        InDrag := true
                    }
                    if (BordoVal > 0)
                        Sleep BordoVal
                } else if (InDrag) {
                    Click "Up"
                    InDrag := false
                }
            }
            if (InDrag) {
                Click "Up"
                InDrag := false
            }
        }

        ; Cambio colore attivo opzionale a fine passata
        if (on && Colore_Attuale < NumColori)
            _AdvanceToNextColor(ColorSwitchMode)
    }

    Click "Up"

    if (on) {
        on := false
        ProgressBar.Value   := 100
        LabelProgress.Value := "✅ Completato!"
        SoundBeep 1500, 300
        ShowTempTip("🎉 LAVORO FINITO!", 3000)
    }
}
