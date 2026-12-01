; ==============================================================================
; HOTKEYS.AHK — Gestione hotkey dinamiche (Solo AutoCalibra, Reset, Avvia/Stop)
; ==============================================================================

ToggleGui() {
    if WinExist("ahk_id " MainGui.Hwnd) {
        MainGui.Hide()
    } else {
        guiX := Max(20, A_ScreenWidth - 315)
        MainGui.Show("x" guiX " y25")
    }
}

_BindActiveHotkeys() {
    Global HK3, HK_Auto, HK_Start
    if (Trim(HK3) != "")
        try Hotkey(HK3, (*) => ResetCal(), "On")
    if (Trim(HK_Auto) != "")
        try Hotkey(HK_Auto, (*) => AutoCalibrate(), "On")
    if (Trim(HK_Start) != "")
        try Hotkey(HK_Start, (*) => StartBot(), "On")
}

; Chiamata una sola volta all'avvio: registra le hotkey senza beep né riscrittura INI
InitHotkeys() {
    _BindActiveHotkeys()
}

; Salva i parametri del Tab 1 su INI (chiamata automaticamente all'avvio del bot)
SaveSettingsOnly() {
    try {
        IniWrite(Trim(GridEdit.Value),        IniFile, "Settings", "Grid")
        IniWrite(Trim(ColoriEdit.Value),      IniFile, "Settings", "Colors")
        IniWrite(SpeedDropdown.Text,          IniFile, "Settings", "Speed")
        IniWrite(ColorSwitchDropdown.Text,    IniFile, "Settings", "ColorSwitch")
    }
}

SaveAndApply() {
    Global HK3, HK_Auto, HK_Start

    newHK3     := Trim(HK3_Edit.Value)     != "" ? Trim(HK3_Edit.Value)     : "F3"
    newHKAuto  := Trim(HKAuto_Edit.Value)  != "" ? Trim(HKAuto_Edit.Value)  : "F5"
    newHKStart := Trim(HKStart_Edit.Value) != "" ? Trim(HKStart_Edit.Value) : "z"

    ; Rimozione hotkey precedenti prima di riregistrarle
    if (Trim(HK3) != "")
        try Hotkey(HK3, "Off")
    if (Trim(HK_Auto) != "")
        try Hotkey(HK_Auto, "Off")
    if (Trim(HK_Start) != "")
        try Hotkey(HK_Start, "Off")

    HK3      := newHK3
    HK_Auto  := newHKAuto
    HK_Start := newHKStart

    ; Persistenza su INI
    SaveSettingsOnly()
    try {
        IniWrite(HK3,      IniFile, "Hotkeys", "Reset")
        IniWrite(HK_Auto,  IniFile, "Hotkeys", "AutoCalib")
        IniWrite(HK_Start, IniFile, "Hotkeys", "Start")
    }

    ; Registrazione nuove hotkey
    _BindActiveHotkeys()

    SoundBeep 1500, 150
    ShowTempTip("💾 Impostazioni salvate e applicate!", 1500)
}
