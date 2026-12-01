; ==============================================================================
; CONFIG.AHK — Costanti, variabili globali e lettura impostazioni da INI
; ==============================================================================

; Versione centralizzata (Schema: YY.MINOR.PATCH)
Global APP_VERSION := "26.5.0"
Global APP_TITLE   := "PixelBot v" APP_VERSION
Global GAME_WIN    := "ColoringPixels"

; Lo sfondo di Coloring Pixels è RGB(20,20,20) → somma RGB = 60.
; Le celle del canvas (anche in Dark Mode) hanno somma RGB >= 96 (corpo 156, testo 96).
; Una soglia di 75 separa nettamente lo sfondo scuro da qualsiasi cella del canvas.
Global DRAW_THRESH := 75

; --- Stato runtime e autocalibrazione ---
Global X_Min       := 0
Global Y_Min       := 0
Global X_Max       := 0
Global Y_Max       := 0
Global Edge_Left   := 0
Global Edge_Top    := 0
Global Edge_Right  := 0
Global Edge_Bottom := 0
Global Calibrato   := false
Global IsWaiting   := false
Global on          := false

; --- Percorso INI (stesso livello dell'exe / dello script root) ---
Global IniFile := A_ScriptDir "\PixelBot_Settings.ini"

; --- Lettura impostazioni salvate (con valori di default al primo avvio) ---
Global Grid_Saved        := IniRead(IniFile, "Settings", "Grid",        "32x32")
Global Colors_Saved      := IniRead(IniFile, "Settings", "Colors",      "10")
Global Speed_Saved       := IniRead(IniFile, "Settings", "Speed",       "1.0x (Originale)")
Global ColorSwitch_Saved := IniRead(IniFile, "Settings", "ColorSwitch", "Auto (Gioco)")
Global HK3               := IniRead(IniFile, "Hotkeys",  "Reset",       "F3")
Global HK_Auto           := IniRead(IniFile, "Hotkeys",  "AutoCalib",   "F5")
Global HK_Start          := IniRead(IniFile, "Hotkeys",  "Start",       "z")

; --- Compatibilità retroattiva con vecchi file INI ---
if (IsInteger(Speed_Saved)) {
    Speed_Saved := "1.0x (Originale)"
}
