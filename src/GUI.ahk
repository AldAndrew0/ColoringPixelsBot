; ==============================================================================
; GUI.AHK — Interfaccia compatta con SOLO AutoCalibrazione e Auto-Hide sul gioco
; ==============================================================================

MainGui := Gui("+AlwaysOnTop", APP_TITLE)
MainGui.OnEvent("Close", (*) => ExitApp())
MainGui.SetFont("s9", "Segoe UI")

; ── Header ───────────────────────────────────────────────────────────────────
MainGui.SetFont("s10 bold")
MainGui.Add("Text", "x0 y8 w285 Center", "🎨 " APP_TITLE)
MainGui.SetFont("s9 norm")

; ── Tab container (2 Tab: Bot & AutoCalibra | Tasti) ─────────────────────────
Tabs := MainGui.Add("Tab3", "x5 y30 w275 h325", ["  🤖 Bot & Calibra  ", "  ⌨ Tasti  "])

; ══════════════════════════════════════════════════════════════════════════════
; TAB 1 — BOT & AUTOCALIBRAZIONE
; ══════════════════════════════════════════════════════════════════════════════
Tabs.UseTab(1)

MainGui.Add("Text", "x15 y66 w95", "Griglia (NxM):")
Global GridEdit := MainGui.Add("Edit", "x115 y63 w145", Grid_Saved)
GridEdit.OnEvent("Change", (*) => SyncAutoCentersWithGrid())

MainGui.Add("Text", "x15 y96 w95", "N. Colori:")
Global ColoriEdit := MainGui.Add("Edit", "x115 y93 w145", Colors_Saved)

MainGui.Add("Text", "x15 y126 w95", "Velocità:")
SpeedArray := ["0.50x (Lento)", "0.75x", "1.0x (Originale)", "1.25x", "1.50x", "2.0x", "3.0x (Max)"]
Global SpeedDropdown := MainGui.Add("DropDownList", "x115 y123 w145", SpeedArray)
try SpeedDropdown.Choose(Speed_Saved)
catch
    SpeedDropdown.Choose("1.0x (Originale)")

MainGui.Add("Text", "x15 y156 w95", "Cambio Colore:")
ColorSwitchArray := ["Auto (Gioco)", "Rotellina Giù", "Rotellina Su", "Freccia Destra"]
Global ColorSwitchDropdown := MainGui.Add("DropDownList", "x115 y153 w145", ColorSwitchArray)
try ColorSwitchDropdown.Choose(ColorSwitch_Saved)
catch
    ColorSwitchDropdown.Choose("Auto (Gioco)")

; Pulsanti AutoCalibra e Reset
BtnAutoCalib := MainGui.Add("Button", "x15 y186 w155 h28", "🤖 AutoCalibra (F5)")
BtnAutoCalib.OnEvent("Click", (*) => AutoCalibrate())
BtnReset := MainGui.Add("Button", "x176 y186 w84 h28", "🔄 Reset")
BtnReset.OnEvent("Click", (*) => ResetCal())

; Stato calibrazione e coordinate
MainGui.SetFont("s8")
Global LabelCalibStatus := MainGui.Add("Text", "x15 y219 w245", "⚠️ Non calibrato (premi F5 o Avvia)")
Global LabelPos1        := MainGui.Add("Text", "x15 y234 w245 cGray", "Cella 1 (↖):   non calibrato")
Global LabelPos2        := MainGui.Add("Text", "x15 y248 w245 cGray", "Cella Fine (↘): non calibrato")
MainGui.SetFont("s9 norm")

; Pulsante Avvia / Stop (nasconde automaticamente la GUI)
BtnStartStop := MainGui.Add("Button", "x15 y268 w245 h32", "▶  AVVIA  (Nasconde GUI e Colora)")
BtnStartStop.OnEvent("Click", (*) => StartBot())

Global ProgressBar   := MainGui.Add("Progress", "x15 y306 w245 h10 Range0-100", 0)
MainGui.SetFont("s8 cGray")
Global LabelProgress := MainGui.Add("Text",     "x15 y320 w245 Center", "F4 mostra/nasconde  •  ESC stop")
MainGui.SetFont("s9 norm")

; ══════════════════════════════════════════════════════════════════════════════
; TAB 2 — TASTI
; ══════════════════════════════════════════════════════════════════════════════
Tabs.UseTab(2)

MainGui.SetFont("s8 cGray")
MainGui.Add("Text", "x15 y74  w95", "AutoCalibra:")
MainGui.SetFont("s9 norm")
Global HKAuto_Edit  := MainGui.Add("Hotkey", "x115 y71  w145", HK_Auto)

MainGui.SetFont("s8 cGray")
MainGui.Add("Text", "x15 y110 w95", "Reset Cal.:")
MainGui.SetFont("s9 norm")
Global HK3_Edit     := MainGui.Add("Hotkey", "x115 y107 w145", HK3)

MainGui.SetFont("s8 cGray")
MainGui.Add("Text", "x15 y146 w95", "Avvia/Stop:")
MainGui.SetFont("s9 norm")
Global HKStart_Edit := MainGui.Add("Hotkey", "x115 y143 w145", HK_Start)

BtnSave := MainGui.Add("Button", "x15 y192 w245 h32", "💾  SALVA E APPLICA TASTI")
BtnSave.OnEvent("Click", (*) => SaveAndApply())

MainGui.SetFont("s8 cGray")
MainGui.Add("Text", "x15 y240 w245", "💡 All'avvio o con AutoCalibra la finestra")
MainGui.Add("Text", "x15 y255 w245", "   si nasconde da sola per mostrare il gioco.")
MainGui.Add("Text", "x15 y275 w245", "💡 Premi F4 in qualsiasi momento per")
MainGui.Add("Text", "x15 y290 w245", "   riaprire o nascondere questo pannello.")
MainGui.SetFont("s9 norm")

; ══════════════════════════════════════════════════════════════════════════════
Tabs.UseTab(0)
; Mostra la finestra in alto a destra (non al centro sopra il disegno)
guiX := Max(20, A_ScreenWidth - 315)
MainGui.Show("AutoSize x" guiX " y25")
