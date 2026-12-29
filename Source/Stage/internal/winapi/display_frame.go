//go:build windows

package winapi

import (
	"syscall"
	"unsafe"
)

var (
	getDisplayFrame     = user32.NewProc("GetPropW")
	displayFrameName, _ = syscall.UTF16PtrFromString("Muelle.DisplayFrame.1")
)

// DisplayFrame reports whether the per-monitor full-screen controller is
// managing this one HWND. Other windows of the same app stay on their stage.
func DisplayFrame(h HWND) bool {
	v, _, _ := getDisplayFrame.Call(uintptr(h), uintptr(unsafe.Pointer(displayFrameName)))
	return v != 0
}
