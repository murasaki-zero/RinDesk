package stage

import (
	"slices"
	"testing"
	"time"
)

func TestFullScreenGroup(t *testing.T) {
	for _, keep := range []bool{false, true} {
		var d Display
		d.Keep(keep)
		now := time.Now()
		pair := []string{"browser", "notes"}
		d.Switch(pair, now)
		d.Strip([]string{"browser", "notes", "editor"})
		d.Suspend(map[string]bool{"browser": true})
		if len(d.Prune(func(k string) bool { return k == "notes" }, now.Add(10*time.Second))) != 0 {
			t.Fatal("pruned a fullscreen member")
		}
		d.Strip([]string{"notes", "editor"})
		if !slices.Equal(d.Stage(), pair) {
			t.Fatal("active group lost", d.Stage())
		}
		d.Switch([]string{"editor"}, now)
		for _, card := range d.Strip([]string{"editor", "notes"}) {
			if len(card) == 0 || slices.Contains(card, "browser") {
				t.Fatal("unexpected thumbnail", card)
			}
		}
		if !slices.Equal(d.SetOf("browser"), pair) {
			t.Fatal("parked group lost", d.SetOf("browser"))
		}
		// Pick the visible card even with its first member away.
		d.Switch([]string{"notes"}, now)
		if !slices.Equal(d.Stage(), pair) {
			t.Fatal("partial card split the group", d.Stage())
		}
		d.Suspend(map[string]bool{"browser": true, "notes": true})
		d.Switch([]string{"editor"}, now)
		d.Strip([]string{"editor"})
		if !slices.Equal(d.SetOf("notes"), pair) {
			t.Fatal("both fullscreen split")
		}
		d.Suspend(map[string]bool{"notes": true})
		d.Strip([]string{"browser", "editor"})
		d.Switch(d.SetOf("browser"), now)
		d.Suspend(nil)
		d.Strip([]string{"browser", "notes", "editor"})
		if !slices.Equal(d.Stage(), pair) {
			t.Fatal("group did not return", d.Stage())
		}
		d.Suspend(map[string]bool{"browser": true})
		d.Strip([]string{"notes", "editor"})
		d.Suspend(nil)
		d.Prune(func(k string) bool { return k == "notes" }, now.Add(20*time.Second))
		d.Strip([]string{"notes", "editor"})
		if !slices.Equal(d.Stage(), []string{"notes"}) || len(d.SetOf("notes")) != 1 {
			t.Fatal("closed member retained")
		}
	}
}
func TestFullScreenIndependentDisplays(t *testing.T) {
	var primary, secondary Display
	for _, d := range []*Display{&primary, &secondary} {
		d.Switch([]string{"a", "b"}, time.Now())
	}
	primary.Suspend(map[string]bool{"a": true})
	for _, d := range []*Display{&primary, &secondary} {
		d.Prune(func(k string) bool { return k == "b" }, time.Now().Add(time.Minute))
		d.Strip([]string{"b"})
	}
	if len(primary.Stage()) != 2 || len(secondary.Stage()) != 1 {
		t.Fatal("per display isolation")
	}
}
