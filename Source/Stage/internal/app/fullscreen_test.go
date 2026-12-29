package app

import (
	"os"
	"path/filepath"
	"slices"
	"testing"
	"time"

	"github.com/e1roy/stage_manager_for_windows/internal/catalog"
	"github.com/e1roy/stage_manager_for_windows/internal/winapi"
)

func TestFullScreenStageCard(t *testing.T) {
	now := time.Now()
	a := &App{}
	d := newDisplay(winapi.Monitor{})
	pair := []string{"a", "b"}
	d.model.Switch(pair, now)
	a.arrange(d, groupsOfApps("a", "b", "c"), now)
	d.model.Suspend(map[string]bool{"b": true})
	d.model.Switch([]string{"c"}, now)
	a.arrange(d, groupsOfApps("a", "c"), now)
	if len(d.sets) != 1 || !slices.Equal(d.sets[0].names(), []string{"a"}) {
		t.Fatal("bad partial card")
	}
	r := switchRequest{d: d, next: d.sets[0].names()}
	r.commit(now)
	if !slices.Equal(d.model.Stage(), pair) {
		t.Fatal("clicking the visible card split the set")
	}
	d.model.Suspend(nil)
	a.arrange(d, groupsOfApps("b", "a", "c"), now)
	if len(d.onStage) != 2 || d.onStage[0].app != "a" || d.onStage[1].app != "b" {
		t.Fatal("stage did not recover its pair")
	}
}

func TestResumeOnlyMatchingWindows(t *testing.T) {
	dir := t.TempDir()
	file := filepath.Join(dir, "resume-stage-once.json")
	if err := os.WriteFile(file, []byte(`{"1":41,"2":42,"3":43}`), 0600); err != nil {
		t.Fatal(err)
	}
	groups := groupsOfApps("a", "b", "c")
	groups[0].windows = []catalog.Window{{HWND: 1, PID: 41}}
	groups[1].windows = []catalog.Window{{HWND: 2, PID: 42}}
	groups[2].windows = []catalog.Window{{HWND: 3, PID: 90}}
	r := readStageResume(dir)
	if !slices.Equal(r.active(groups), []string{"a", "b"}) {
		t.Fatal("wrong resume members")
	}
	if readStageResume(dir) != nil {
		t.Fatal("reused snapshot")
	}
}
