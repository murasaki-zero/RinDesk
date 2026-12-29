package stage

import "slices"

// Suspend replaces the set of apps temporarily absent due to full screen.
// A closed window vanishes from the next snapshot and is pruned as usual.
func (d *Display) Suspend(apps map[string]bool) {
	d.suspended = apps
}

// A card shows only actual windows. When picking that card, take suspended
// members along in their original order, without bringing unrelated apps.
func (d *Display) withSuspended(next []string) []string {
	if len(d.suspended) == 0 || len(next) == 0 {
		return next
	}
	var out []string
	for _, app := range next {
		if slices.Contains(out, app) {
			continue
		}
		set := d.SetOf(app)
		if !slices.ContainsFunc(set, func(s string) bool { return d.suspended[s] }) {
			out = append(out, app)
			continue
		}
		for _, member := range set {
			if (d.suspended[member] || slices.Contains(next, member)) && !slices.Contains(out, member) {
				out = append(out, member)
			}
		}
	}
	return out
}
