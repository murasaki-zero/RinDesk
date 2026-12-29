package app

import (
	"github.com/e1roy/stage_manager_for_windows/internal/winapi"
	"slices"
	"testing"
	"time"
)

func TestWallpaperRoundTrip(t *testing.T) {
	var d, other display
	d.model.Switch([]string{"a", "b"}, time.Now())
	d.wallpaper = wallpaperState{d.model.Stage(), 2}
	(&switchRequest{d: &d}).commit(time.Now())
	if !d.model.Empty() || len(other.wallpaper.apps) > 0 {
		t.Fatal("clear or isolation")
	}
	s := d.wallpaper
	next, h := s.restore(groupsOfApps("a", "b", "c"))
	if !slices.Equal(next, []string{"a", "b"}) || h != 2 {
		t.Fatal(next, h)
	}
	(&switchRequest{d: &d, next: next}).commit(time.Now())
	if len(d.wallpaper.apps) != 0 || !d.model.OnStage("b") {
		t.Fatal("stale")
	}
	next, h = s.restore(groupsOfApps("a", "c"))
	if !slices.Equal(next, []string{"a"}) || h != 0 {
		t.Fatal(next, h)
	}
	if next, _ := s.restore(nil); len(next) != 0 {
		t.Fatal("closed")
	}
	if nearWallpaper(winapi.Point{}, winapi.Point{X: 9}) {
		t.Fatal("drag")
	}
}
