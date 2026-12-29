package app

import (
	"encoding/json"
	"os"
	"path/filepath"
	"slices"
	"time"

	"github.com/e1roy/stage_manager_for_windows/internal/winapi"
)

// An in-place update can hand off the windows that were on stage just
// before the old version returned all parked windows to the desktop.
// This short-lived list contains only HWNDs and PIDs, never titles.
type stageResume map[winapi.HWND]uint32

// Packages can virtualize LOCALAPPDATA. The updater writes its one-time
// handoff outside that redirected tree so both launch contexts see it.
func readUpdateResume(dir string) stageResume {
	if home, err := os.UserHomeDir(); err == nil {
		if current := readStageResume(filepath.Join(home, "DesktopPluginLauncher")); current != nil {
			return current
		}
	}
	return readStageResume(dir)
}

func readStageResume(dir string) stageResume {
	path := filepath.Join(dir, "resume-stage-once.json")
	stat, err := os.Stat(path)
	if err != nil {
		return nil
	}
	defer os.Remove(path)
	if stat.Size() > 65536 || time.Since(stat.ModTime()) > time.Minute {
		return nil
	}
	data, err := os.ReadFile(path)
	if err != nil {
		return nil
	}
	var r stageResume
	if json.Unmarshal(data, &r) != nil {
		return nil
	}
	return r
}

func (r stageResume) active(groups []*group) []string {
	var members []string
	if len(r) == 0 {
		return nil
	}
	for _, g := range groups {
		for _, w := range g.windows {
			if r[w.HWND] != 0 && r[w.HWND] == w.PID && !slices.Contains(members, g.app) {
				members = append(members, g.app)
				break
			}
		}
	}
	return members
}
