#Requires AutoHotkey v2.0
#SingleInstance Force
#MaxThreadsPerHotkey 2

CoordMode "Mouse", "Screen"
CoordMode "ToolTip", "Screen"
CoordMode "Pixel", "Screen"
SetMouseDelay -1
SetDefaultMouseSpeed 0

#Include src/Config.ahk
#Include src/GDI.ahk
#Include src/Calibration.ahk
#Include src/Bot.ahk
#Include src/GUI.ahk
#Include src/Hotkeys.ahk

; --- AVVIO ---
; Registra F4 per mostrare/nascondere la GUI e Esc per stop di emergenza
Hotkey("F4", (*) => ToggleGui())
Hotkey("~Escape", (*) => EmergencyStop())

; Registrazione silenziosa iniziale delle hotkey salvate nell'INI
InitHotkeys()
