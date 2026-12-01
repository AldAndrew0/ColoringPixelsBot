; ==============================================================================
; GUI.AHK — Interfaccia compatta a 3 tab: Bot | Calibra | Tasti
; ==============================================================================

MainGui := Gui("+AlwaysOnTop", APP_TITLE)
MainGui.OnEvent("Close", (*) => ExitApp())
MainGui.SetFont("s9", "Segoe UI")

; ── Header ───────────────────────────────────────────────────────────────────
MainGui.SetFont("s10 bold")
MainGui.Add("Text", "x0 y8 w285 Center", "🎨 " APP_TITLE)
MainGui.SetFont("s9 norm")

; ── Tab container ─────────────────────────────────────────────────────────────
Tabs := MainGui.Add("Tab3", "x5 y30 w275 h315", ["  🤖 Bot  ", "  📐 Calibra  ", "  ⌨ Tasti  "])

; ══════════════════════════════════════════════════════════════════════════════
; TAB 1 — BOT
; ══════════════════════════════════════════════════════════════════════════════
Tabs.UseTab(1)

MainGui.Add("Text", "x15 y68 w95", "Griglia (NxM):")
Global GridEdit := MainGui.Add("Edit", "x115 y65 w145", Grid_Saved)
GridEdit.OnEvent("Change", (*) => SyncAutoCentersWithGrid())

MainGui.Add("Text", "x15 y98 w95", "N. Colori:")
Global ColoriEdit := MainGui.Add("Edit", "x115 y95 w145", Colors_Saved)

MainGui.Add("Text", "x15 y128 w95", "Velocità:")
SpeedArray := ["0.50x (Lento)", "0.75x", "1.0x (Originale)", "1.25x", "1.50x", "2.0x", "3.0x (Max)"]
Global SpeedDropdown := MainGui.Add("DropDownList", "x115 y125 w145", SpeedArray)
try SpeedDropdown.Choose(Speed_Saved)
catch
    SpeedDropdown.Choose("1.0x (Originale)")

MainGui.Add("Text", "x15 y158 w95", "Cambio Colore:")
ColorSwitchArray := ["Auto (Gioco)", "Rotellina Giù", "Rotellina Su", "Freccia Destra"]
Global ColorSwitchDropdown := MainGui.Add("DropDownList", "x115 y155 w145", ColorSwitchArray)
try ColorSwitchDropdown.Choose(ColorSwitch_Saved)
catch
    ColorSwitchDropdown.Choose("Auto (Gioco)")

BtnStartStop := MainGui.Add("Button", "x15 y190 w245 h32", "▶  AVVIA   /   ■  STOP")
BtnStartStop.OnEvent("Click", (*) => StartBot())

Global ProgressBar   := MainGui.Add("Progress", "x15 y232 w245 h12 Range0-100", 0)
Global LabelProgress := MainGui.Add("Text",     "x15 y249 w245 cGray", "In attesa...")

MainGui.SetFont("s8 cGray")
MainGui.Add("Text", "x15 y285 w245 Center", "F4 mostra/nasconde  •  ESC stop emergenza")
MainGui.SetFont("s9 norm")

; ══════════════════════════════════════════════════════════════════════════════
; TAB 2 — CALIBRA
; ══════════════════════════════════════════════════════════════════════════════
Tabs.UseTab(2)

MainGui.SetFont("s8 cGray")
MainGui.Add("Text", "x15 y67 w245", "Angolo 1  ↖  (centro cella alto-sinistra)")
MainGui.SetFont("s9 norm")
Global LabelPos1 := MainGui.Add("Text", "x15 y82 w245", "Angolo 1 (↖):  non registrato")

BtnPos1 := MainGui.Add("Button", "x15 y102 w118 h28", "📌 Registra A1")
BtnPos1.OnEvent("Click", (*) => SetPos1())
BtnAutoCalib := MainGui.Add("Button", "x142 y102 w118 h28", "🤖 AutoCalibra")
BtnAutoCalib.OnEvent("Click", (*) => AutoCalibrate())

MainGui.SetFont("s8 cGray")
MainGui.Add("Text", "x15 y143 w245", "Angolo 2  ↘  (centro cella basso-destra)")
MainGui.SetFont("s9 norm")
Global LabelPos2 := MainGui.Add("Text", "x15 y158 w245", "Angolo 2 (↘):  non registrato")

BtnPos2 := MainGui.Add("Button", "x15 y178 w118 h28", "📌 Registra A2")
BtnPos2.OnEvent("Click", (*) => SetPos2())
BtnReset := MainGui.Add("Button", "x142 y178 w118 h28", "🔄 Reset Cal.")
BtnReset.OnEvent("Click", (*) => ResetCal())

MainGui.SetFont("s8 cGray")
MainGui.Add("Text", "x15 y222 w245", "💡 F5  →  AutoCalibra GDI (nasconde la GUI)")
MainGui.Add("Text", "x15 y238 w245", "💡 F1 / F2  →  Registra manualmente i centri")
MainGui.Add("Text", "x15 y254 w245", "💡 I centri cella si adattano alla Griglia NxM")
MainGui.SetFont("s9 norm")

; ══════════════════════════════════════════════════════════════════════════════
; TAB 3 — TASTI
; ══════════════════════════════════════════════════════════════════════════════
Tabs.UseTab(3)

MainGui.SetFont("s8 cGray")
MainGui.Add("Text", "x15 y70  w95", "Angolo 1:")
MainGui.SetFont("s9 norm")
Global HK1_Edit     := MainGui.Add("Hotkey", "x115 y67  w145", HK1)

MainGui.SetFont("s8 cGray")
MainGui.Add("Text", "x15 y102 w95", "Angolo 2:")
MainGui.SetFont("s9 norm")
Global HK2_Edit     := MainGui.Add("Hotkey", "x115 y99  w145", HK2)

MainGui.SetFont("s8 cGray")
MainGui.Add("Text", "x15 y134 w95", "Reset Cal.:")
MainGui.SetFont("s9 norm")
Global HK3_Edit     := MainGui.Add("Hotkey", "x115 y131 w145", HK3)

MainGui.SetFont("s8 cGray")
MainGui.Add("Text", "x15 y166 w95", "AutoCalibra:")
MainGui.SetFont("s9 norm")
Global HKAuto_Edit  := MainGui.Add("Hotkey", "x115 y163 w145", HK_Auto)

MainGui.SetFont("s8 cGray")
MainGui.Add("Text", "x15 y198 w95", "Avvia/Stop:")
MainGui.SetFont("s9 norm")
Global HKStart_Edit := MainGui.Add("Hotkey", "x115 y195 w145", HK_Start)

BtnSave := MainGui.Add("Button", "x15 y234 w245 h32", "💾  SALVA E APPLICA TASTI")
BtnSave.OnEvent("Click", (*) => SaveAndApply())

; ══════════════════════════════════════════════════════════════════════════════
Tabs.UseTab(0)
MainGui.Show("AutoSize Center")
