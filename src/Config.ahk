; ==============================================================================
; CONFIG.AHK — Costanti, variabili globali e lettura impostazioni da INI
; ==============================================================================

; Versione centralizzata (Schema: YY.MINOR.PATCH)
Global APP_VERSION := "26.5.0"
Global APP_TITLE   := "PixelBot v" APP_VERSION
Global GAME_WIN    := "ColoringPixels"
Global DRAW_THRESH := 20

; --- Stato runtime e calibrazione ---
Global X_Min       := 0
Global Y_Min       := 0
Global X_Max       := 0
Global Y_Max       := 0
Global Edge_Left   := 0
Global Edge_Top    := 0
Global Edge_Right  := 0
Global Edge_Bottom := 0
Global HasPos1     := false
Global HasPos2     := false
Global CalibMode   := "none"   ; "none" | "manual" | "auto"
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
Global HK1               := IniRead(IniFile, "Hotkeys",  "Angle1",      "F1")
Global HK2               := IniRead(IniFile, "Hotkeys",  "Angle2",      "F2")
Global HK3               := IniRead(IniFile, "Hotkeys",  "Reset",       "F3")
Global HK_Auto           := IniRead(IniFile, "Hotkeys",  "AutoCalib",   "F5")
Global HK_Start          := IniRead(IniFile, "Hotkeys",  "Start",       "z")

; --- Compatibilità retroattiva con vecchi file INI ---
if (IsInteger(Speed_Saved)) {
    Speed_Saved := "1.0x (Originale)"
}
