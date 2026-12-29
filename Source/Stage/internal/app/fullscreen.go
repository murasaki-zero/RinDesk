package app

import (
	"github.com/e1roy/stage_manager_for_windows/internal/winapi"
)

// Keep the logical group of an independently full-screen window. Its real
// HWND is not a candidate for parking or flying to the strip. Other windows
// of the same app continue to participate normally on each display.
func (a *App) syncFullScreens() bool {
	var tracked map[winapi.HWND]*display
	if len(a.cat.FullScreens) > 0 {
		tracked = make(map[winapi.HWND]*display)
	}
	for _, w := range a.cat.FullScreens {
		tracked[w.HWND] = a.displayByHandle(winapi.MonitorFromWindow(w.HWND))
	}
	previous := a.frameDisplays
	a.frameDisplays = tracked
	if len(previous) == 0 {
		return false
	}
	// Dropping the tag on the focused window may not generate a new
	// foreground event. Restore its entire set if the stage changed away.
	fg := winapi.Foreground()
	if d := previous[fg]; d != nil && tracked[fg] == nil && a.live(d) {
		if w, ok := a.listed(fg); ok && a.displayOf(w) == d && !d.model.OnStage(w.App) {
			a.switchStage(d, d.model.SetOf(w.App), fg, false, true)
			return true
		}
	}
	return false
}

// Switches, overviews and drag completion also rebuild cards between
// refresh ticks. Update membership using the same snapshot as the cards.
func (a *App) suspendFullScreens(d *display, live map[string]*group) {
	if a.cat == nil {
		return
	}
	var absent map[string]bool
	for _, w := range a.cat.FullScreens {
		if live[w.App] != nil || winapi.MonitorFromWindow(w.HWND) != d.mon.Handle {
			continue
		}
		if absent == nil {
			absent = make(map[string]bool)
		}
		absent[w.App] = true
	}
	d.model.Suspend(absent)
}
