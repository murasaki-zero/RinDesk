package app

import (
	"github.com/e1roy/stage_manager_for_windows/internal/catalog"
	"github.com/e1roy/stage_manager_for_windows/internal/winapi"
	"slices"
)

type wallpaperState struct {
	apps  []string
	focus winapi.HWND
}

type wallpaperPress struct {
	down    bool
	display *display
	origin  winapi.Point
	focus   winapi.HWND
}

// A second wallpaper click need not cause a foreground change. Track both
// edges on the existing main-thread poll and commit only on a blank release.
func (a *App) watchWallpaper(p winapi.Point, previous winapi.HWND) {
	b := &a.wallpaper
	down := winapi.LeftButtonDown()
	if !a.ready || !a.settings.ClickDesktopClears || !a.settings.HideInactive || a.quitting {
		if b.down || down {
			*b = wallpaperPress{down: down}
		}
		return
	}
	if down == b.down {
		if down && b.display != nil && !nearWallpaper(b.origin, p) {
			b.display = nil
		}
		if down && previous != 0 && b.display != nil && !catalog.IsDesktop(previous) {
			b.focus = previous
		}
		return
	}
	if down {
		*b = wallpaperPress{down: true, origin: p, focus: previous}
		if a.busy() || len(a.minimizing) > 0 {
			return
		}
		d := a.displayByHandle(winapi.MonitorFromPoint(p))
		if d == nil || !a.managed(d) || d.inOverview {
			return
		}
		if d.strip != nil && d.strip.visible && d.strip.rect.Contains(p) && d.strip.over(p) {
			return
		}
		if catalog.IsDesktop(winapi.Root(winapi.WindowFromPoint(p))) {
			b.display = d
		}
		return
	}
	press := *b
	*b = wallpaperPress{}
	d := press.display
	if d == nil || !a.live(d) || a.busy() || d.inOverview || !nearWallpaper(press.origin, p) || d != a.displayByHandle(winapi.MonitorFromPoint(p)) {
		return
	}
	hit := winapi.WindowFromPoint(p)
	if !catalog.IsDesktop(winapi.Root(hit)) || !winapi.BlankDesktop(p) {
		return
	}
	if !d.model.Empty() {
		d.wallpaper = wallpaperState{apps: d.model.Stage(), focus: press.focus}
		a.switchStage(d, nil, 0, false, false)
		return
	}
	if len(d.wallpaper.apps) == 0 {
		return
	}
	a.windows = a.cat.Windows()
	next, focus := d.wallpaper.restore(a.groupsOf(d))
	d.wallpaper = wallpaperState{}
	if len(next) > 0 {
		a.switchStage(d, next, focus, true, false)
	}
}

func nearWallpaper(p, q winapi.Point) bool {
	dx, dy := p.X-q.X, p.Y-q.Y
	return dx >= -4 && dx <= 4 && dy >= -4 && dy <= 4
}

// Ignore apps closed or moved to another display while the desktop was visible.
func (s wallpaperState) restore(groups []*group) ([]string, winapi.HWND) {
	var next []string
	var focus winapi.HWND
	for _, name := range s.apps {
		for _, g := range groups {
			if name != g.app || len(g.windows) == 0 {
				continue
			}
			next = append(next, name)
			if slices.ContainsFunc(g.windows, func(w catalog.Window) bool { return w.HWND == s.focus }) {
				focus = s.focus
			}
			break
		}
	}
	return next, focus
}
