//! NetEase Cloud Music LRC fetching, parsing, and dual-mode playback sync.
//!
//! Timing prefers the session's real SMTC `Timeline` when available (for example,
//! via BetterNCM `InfLink-rs`). When NetEase's native SMTC publishes an empty
//! timeline (`Start = End = Position = 0`), a monotonic per-track `LocalClock`
//! tracks elapsed time from track change and pauses/resumes with playback state.

use std::{
    collections::HashMap,
    env, fs,
    path::PathBuf,
    sync::{Arc, mpsc},
    thread,
    time::{Duration, Instant},
};

use serde_json::Value;

use super::Timeline;

const MAX_CACHE_ENTRIES: usize = 64;
const HTTP_TIMEOUT: Duration = Duration::from_secs(5);
const USER_AGENT: &str = "Mozilla/5.0";
const DEADLINE_PAD: Duration = Duration::from_millis(15);
const SMTC_START_LEAD: Duration = Duration::from_millis(300);

type FetchResult = ((String, String), Option<Arc<[LyricLine]>>);

#[derive(Clone, Debug, PartialEq, Eq)]
pub(super) struct LyricLine {
    pub time: Duration,
    pub text: String,
}

/// Parses standard LRC text into a sorted timeline of lyric lines.
///
/// Blank lyric lines are preserved so instrumental interludes clear the prior
/// line and fall back to the track title. Non-LRC lines (including NetEase's
/// JSON credit lines) and non-timestamp metadata tags are ignored.
pub(super) fn parse_lrc(raw: &str) -> Vec<LyricLine> {
    let mut offset_ms: i64 = 0;
    let mut entries: Vec<(Duration, String)> = Vec::new();

    for line in raw.lines() {
        let trimmed = line.trim();
        if !trimmed.starts_with('[') {
            continue;
        }

        let mut rest = trimmed;
        let mut timestamps = Vec::new();
        while let Some(after_open) = rest.strip_prefix('[') {
            let Some(close) = after_open.find(']') else {
                break;
            };
            let tag = &after_open[..close];
            if let Some(ts) = parse_timestamp(tag) {
                timestamps.push(ts);
            } else if let Some(val) = parse_offset_tag(tag) {
                offset_ms = val;
            } else if timestamps.is_empty() {
                // Unknown leading metadata tag such as [ar:...], [ti:...], [al:...].
                timestamps.clear();
                break;
            } else {
                break;
            }
            rest = &after_open[close + 1..];
        }

        if timestamps.is_empty() {
            continue;
        }
        let text = rest.trim();
        for time in timestamps {
            entries.push((time, text.to_owned()));
        }
    }

    if entries.is_empty() {
        return Vec::new();
    }

    if offset_ms != 0 {
        for (time, _) in &mut entries {
            let base_ms = time.as_millis().min(i64::MAX as u128) as i64;
            // Standard LRC convention: positive offset shifts lyrics earlier.
            let adjusted = base_ms.saturating_sub(offset_ms).max(0) as u64;
            *time = Duration::from_millis(adjusted);
        }
    }

    entries.sort_by_key(|(time, _)| *time);

    let mut collapsed: Vec<LyricLine> = Vec::with_capacity(entries.len());
    for (time, text) in entries {
        if let Some(last) = collapsed.last_mut()
            && last.time == time
        {
            if !text.is_empty() || last.text.is_empty() {
                last.text = text;
            }
            continue;
        }
        collapsed.push(LyricLine { time, text });
    }

    if collapsed.iter().all(|line| line.text.is_empty()) {
        return Vec::new();
    }
    collapsed
}

fn parse_offset_tag(tag: &str) -> Option<i64> {
    let (key, value) = tag.split_once(':')?;
    if !key.trim().eq_ignore_ascii_case("offset") {
        return None;
    }
    value.trim().parse::<i64>().ok()
}

fn parse_timestamp(tag: &str) -> Option<Duration> {
    let (min_str, rest) = tag.split_once(':')?;
    if min_str.is_empty() || !min_str.bytes().all(|b| b.is_ascii_digit()) {
        return None;
    }
    let minutes = min_str.parse::<u64>().ok()?;

    let (sec_str, frac_str) = match rest.split_once(['.', ':']) {
        Some((sec, frac)) => (sec, Some(frac)),
        None => (rest, None),
    };
    if sec_str.is_empty() || !sec_str.bytes().all(|b| b.is_ascii_digit()) {
        return None;
    }
    let seconds = sec_str.parse::<u64>().ok()?;

    let millis = match frac_str {
        None => 0u64,
        Some(frac) => {
            if frac.is_empty() || !frac.bytes().all(|b| b.is_ascii_digit()) {
                return None;
            }
            match frac.len() {
                1 => frac.parse::<u64>().ok()? * 100,
                2 => frac.parse::<u64>().ok()? * 10,
                3 => frac.parse::<u64>().ok()?,
                _ => frac[..3].parse::<u64>().ok()?,
            }
        }
    };

    let total_ms = minutes
        .checked_mul(60)?
        .checked_add(seconds)?
        .checked_mul(1000)?
        .checked_add(millis)?;
    Some(Duration::from_millis(total_ms))
}

fn normalize(value: &str) -> String {
    value.trim().to_lowercase()
}

fn split_artists(value: &str) -> Vec<String> {
    value
        .split('/')
        .map(normalize)
        .filter(|part| !part.is_empty())
        .collect()
}

fn artists_overlap(wanted: &[String], candidate_names: &[String]) -> bool {
    if wanted.is_empty() || candidate_names.is_empty() {
        return false;
    }
    wanted
        .iter()
        .any(|w| candidate_names.iter().any(|c| c == w))
}

fn extract_id(value: &Value) -> Option<String> {
    match value {
        Value::String(s) => {
            let trimmed = s.trim();
            (!trimmed.is_empty()).then(|| trimmed.to_owned())
        }
        Value::Number(n) => Some(n.to_string()),
        _ => None,
    }
}

fn track_artists(track: &Value) -> Vec<String> {
    let list = track
        .get("artists")
        .or_else(|| track.get("ar"))
        .and_then(Value::as_array);
    let Some(list) = list else {
        return Vec::new();
    };
    list.iter()
        .filter_map(|item| item.get("name").and_then(Value::as_str))
        .map(normalize)
        .filter(|name| !name.is_empty())
        .collect()
}

fn match_track_list<'a>(
    tracks: impl Iterator<Item = &'a Value>,
    norm_title: &str,
    wanted_artists: &[String],
) -> (Option<String>, Option<String>) {
    let mut exact_match = None;
    let mut title_only = None;

    for track in tracks {
        let Some(name) = track.get("name").and_then(Value::as_str) else {
            continue;
        };
        if normalize(name) != norm_title {
            continue;
        }
        let Some(id) = track.get("id").and_then(extract_id) else {
            continue;
        };
        let names = track_artists(track);
        if artists_overlap(wanted_artists, &names) {
            exact_match = Some(id);
            break;
        }
        if title_only.is_none() {
            title_only = Some(id);
        }
    }
    (exact_match, title_only)
}

fn lookup_song_id_in_playing_list(json: &Value, title: &str, artist: &str) -> (Option<String>, Option<String>) {
    let Some(items) = json.get("list").and_then(Value::as_array) else {
        return (None, None);
    };
    let norm_title = normalize(title);
    let wanted_artists = split_artists(artist);
    match_track_list(
        items.iter().map(|item| item.get("track").unwrap_or(item)),
        &norm_title,
        &wanted_artists,
    )
}

fn lookup_song_id_in_fm_play(json: &Value, title: &str, artist: &str) -> (Option<String>, Option<String>) {
    let Some(items) = json.get("queue").and_then(Value::as_array) else {
        return (None, None);
    };
    let norm_title = normalize(title);
    let wanted_artists = split_artists(artist);
    match_track_list(items.iter(), &norm_title, &wanted_artists)
}

fn lookup_local_song_id(title: &str, artist: &str) -> Option<String> {
    let local_app_data = env::var_os("LOCALAPPDATA")?;
    let base = PathBuf::from(local_app_data).join("NetEase\\CloudMusic\\webdata\\file");
    let mut fallback: Option<String> = None;

    for (file_name, matcher) in [
        (
            "playingList",
            lookup_song_id_in_playing_list as fn(&Value, &str, &str) -> (Option<String>, Option<String>),
        ),
        ("fmPlay", lookup_song_id_in_fm_play),
    ] {
        let Ok(bytes) = fs::read(base.join(file_name)) else {
            continue;
        };
        let Ok(json) = serde_json::from_slice::<Value>(&bytes) else {
            continue;
        };
        let (exact, title_only) = matcher(&json, title, artist);
        if exact.is_some() {
            return exact;
        }
        if fallback.is_none() {
            fallback = title_only;
        }
    }

    fallback
}

fn percent_encode(value: &str) -> String {
    let mut out = String::with_capacity(value.len());
    for byte in value.bytes() {
        if byte.is_ascii_alphanumeric() || matches!(byte, b'-' | b'_' | b'.' | b'~') {
            out.push(byte as char);
        } else {
            use std::fmt::Write;
            let _ = write!(&mut out, "%{byte:02X}");
        }
    }
    out
}

fn search_remote_song_id(
    client: &reqwest::blocking::Client,
    title: &str,
    artist: &str,
) -> Option<String> {
    let query = if artist.trim().is_empty() {
        title.trim().to_owned()
    } else {
        format!("{} {}", title.trim(), artist.trim())
    };
    let url = format!(
        "https://music.163.com/api/search/get/web?s={}&type=1&limit=5",
        percent_encode(&query)
    );
    let response = client.get(&url).send().ok()?;
    let json: Value = serde_json::from_slice(&response.bytes().ok()?).ok()?;
    let songs = json
        .get("result")
        .and_then(|result| result.get("songs"))
        .and_then(Value::as_array)?;
    if songs.is_empty() {
        return None;
    }

    let norm_title = normalize(title);
    let wanted_artists = split_artists(artist);
    let (exact, title_only) = match_track_list(songs.iter(), &norm_title, &wanted_artists);
    exact
        .or(title_only)
        .or_else(|| songs.first().and_then(|song| song.get("id")).and_then(extract_id))
}

fn fetch_lyrics(title: &str, artist: &str) -> Option<Arc<[LyricLine]>> {
    let client = reqwest::blocking::Client::builder()
        .timeout(HTTP_TIMEOUT)
        .user_agent(USER_AGENT)
        .build()
        .ok()?;

    let song_id = lookup_local_song_id(title, artist)
        .or_else(|| search_remote_song_id(&client, title, artist))?;

    let url = format!(
        "https://music.163.com/api/song/lyric?id={}&lv=1&tv=1",
        percent_encode(&song_id)
    );
    let response = client.get(&url).send().ok()?;
    let json: Value = serde_json::from_slice(&response.bytes().ok()?).ok()?;
    if json
        .get("nolyric")
        .and_then(Value::as_bool)
        .unwrap_or(false)
        || json
            .get("uncollected")
            .and_then(Value::as_bool)
            .unwrap_or(false)
    {
        return None;
    }
    let raw_lrc = json
        .get("lrc")
        .and_then(|lrc| lrc.get("lyric"))
        .and_then(Value::as_str)?;
    let lines = parse_lrc(raw_lrc);
    (!lines.is_empty()).then(|| Arc::from(lines))
}

/// Monotonic fallback playback clock for sessions without SMTC timeline data.
#[derive(Clone, Copy, Debug, Default)]
struct LocalClock {
    elapsed: Duration,
    anchor: Option<Instant>,
}

impl LocalClock {
    fn reset_at(&mut self, playing: bool, started_at: Instant, lead: Duration) {
        self.elapsed = lead;
        self.anchor = playing.then_some(started_at);
    }

    fn reset(&mut self, playing: bool, now: Instant) {
        self.reset_at(playing, now, Duration::ZERO);
    }

    fn set_playing(&mut self, playing: bool, now: Instant) {
        match (self.anchor, playing) {
            (Some(anchor), false) => {
                self.elapsed = self.elapsed.saturating_add(now.saturating_duration_since(anchor));
                self.anchor = None;
            }
            (None, true) => {
                self.anchor = Some(now);
            }
            _ => {}
        }
    }

    fn position_at(&self, now: Instant) -> Duration {
        self.elapsed
            .saturating_add(self.anchor.map_or(Duration::ZERO, |a| now.saturating_duration_since(a)))
    }
}

pub(super) struct LyricsEngine {
    cache: HashMap<(String, String), Option<Arc<[LyricLine]>>>,
    in_flight: Option<(String, String)>,
    tx: mpsc::Sender<FetchResult>,
    rx: mpsc::Receiver<FetchResult>,
    active_song: Option<(u64, String, String)>,
    clock: LocalClock,
    next_deadline: Option<Instant>,
}

impl LyricsEngine {
    pub(super) fn new() -> Self {
        let (tx, rx) = mpsc::channel();
        Self {
            cache: HashMap::new(),
            in_flight: None,
            tx,
            rx,
            active_song: None,
            clock: LocalClock::default(),
            next_deadline: None,
        }
    }

    pub(super) fn next_deadline(&self) -> Option<Instant> {
        self.next_deadline
    }

    pub(super) fn clear(&mut self) {
        self.active_song = None;
        self.next_deadline = None;
    }

    pub(super) fn reset_clock(&mut self, playing: bool, now: Instant) {
        self.clock.reset(playing, now);
        self.next_deadline = None;
    }

    #[expect(
        clippy::too_many_arguments,
        reason = "Lyrics lookup combines session identity, playback state, optional timeline, and wake hook"
    )]
    pub(super) fn update(
        &mut self,
        is_cloudmusic: bool,
        title: &str,
        artist: &str,
        player_id: u64,
        playing: bool,
        real_timeline: Option<Timeline>,
        track_started_at: Instant,
        now: Instant,
        wake: impl Fn() + Send + 'static,
    ) -> Option<String> {
        while let Ok((key, result)) = self.rx.try_recv() {
            if self.in_flight.as_ref() == Some(&key) {
                self.in_flight = None;
            }
            if self.cache.len() >= MAX_CACHE_ENTRIES && !self.cache.contains_key(&key) {
                self.cache.clear();
            }
            self.cache.insert(key, result);
        }

        self.next_deadline = None;
        if !is_cloudmusic || title.trim().is_empty() {
            self.clear();
            return None;
        }

        let same_song = self
            .active_song
            .as_ref()
            .is_some_and(|(active_player, t, a)| {
                *active_player == player_id && t == title && a == artist
            });
        if !same_song {
            self.active_song = Some((player_id, title.to_owned(), artist.to_owned()));
            self.clock
                .reset_at(playing, track_started_at, SMTC_START_LEAD);
        } else {
            self.clock.set_playing(playing, now);
        }

        let needs_fetch = !self
            .cache
            .iter()
            .any(|((t, a), _)| t == title && a == artist)
            && self
                .in_flight
                .as_ref()
                .is_none_or(|(t, a)| t != title || a != artist);
        if needs_fetch {
            let key = (title.to_owned(), artist.to_owned());
            self.in_flight = Some(key.clone());
            let tx = self.tx.clone();
            let _ = thread::Builder::new()
                .name("muelle-lyrics".into())
                .spawn(move || {
                    let result = fetch_lyrics(&key.0, &key.1);
                    let _ = tx.send((key, result));
                    wake();
                });
        }

        if !playing {
            return None;
        }

        let lines = self
            .cache
            .iter()
            .find(|((t, a), _)| t == title && a == artist)
            .and_then(|(_, v)| v.as_deref())?;

        let pos = real_timeline.map_or_else(|| self.clock.position_at(now), |tl| tl.position_at(now));
        let next_idx = lines.partition_point(|line| line.time <= pos);
        if let Some(next_line) = lines.get(next_idx) {
            let wait = next_line.time.saturating_sub(pos) + DEADLINE_PAD;
            self.next_deadline = Some(now + wait);
        }
        if next_idx == 0 {
            return None;
        }
        let active = &lines[next_idx - 1].text;
        (!active.is_empty()).then(|| active.clone())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn parse_lrc_supports_multi_timestamps_fractions_offset_and_interludes() {
        let raw = r#"
{"t":0,"c":[{"tx":"作词: Test"}]}
[ar:Artist]
[ti:Song]
[offset:500]
[00:10.5][00:30:25]Chorus
[00:05.00]Verse 1
[00:05.000]Verse 1 Override
[00:15.1234]
[00:01]Intro
"#;
        let lines = parse_lrc(raw);
        assert_eq!(
            lines,
            vec![
                LyricLine {
                    time: Duration::from_millis(500),
                    text: "Intro".into(),
                },
                LyricLine {
                    time: Duration::from_millis(4_500),
                    text: "Verse 1 Override".into(),
                },
                LyricLine {
                    time: Duration::from_millis(10_000),
                    text: "Chorus".into(),
                },
                LyricLine {
                    time: Duration::from_millis(14_623),
                    text: String::new(),
                },
                LyricLine {
                    time: Duration::from_millis(29_750),
                    text: "Chorus".into(),
                },
            ]
        );
    }

    #[test]
    fn parse_lrc_clamps_negative_offset_times_and_drops_empty_only_lrc() {
        let lines = parse_lrc("[offset:5000]\n[00:02.00]Early");
        assert_eq!(
            lines,
            vec![LyricLine {
                time: Duration::ZERO,
                text: "Early".into(),
            }]
        );
        assert!(parse_lrc("[00:01.00]\n[00:05.00]   ").is_empty());
        assert!(parse_lrc("plain text without brackets").is_empty());
    }

    #[test]
    fn local_song_matching_handles_playing_list_fm_play_and_multi_artists() {
        let playing_list = serde_json::json!({
            "list": [
                {
                    "track": {
                        "id": 1001,
                        "name": "Song A",
                        "artists": [{ "name": "Other" }]
                    }
                },
                {
                    "track": {
                        "id": "2002",
                        "name": "Song A",
                        "artists": [{ "name": "Alice" }, { "name": "Bob" }]
                    }
                }
            ]
        });
        assert_eq!(
            lookup_song_id_in_playing_list(&playing_list, "song a", "Bob / Carol"),
            (Some("2002".into()), Some("1001".into()))
        );
        assert_eq!(
            lookup_song_id_in_playing_list(&playing_list, "Song A", "Unknown"),
            (None, Some("1001".into()))
        );

        let fm_play = serde_json::json!({
            "queue": [
                {
                    "id": 3003,
                    "name": "FM Track",
                    "artists": [{ "name": "茶理理" }]
                }
            ]
        });
        assert_eq!(
            lookup_song_id_in_fm_play(&fm_play, "FM Track", "茶理理"),
            (Some("3003".into()), None)
        );
    }

    #[test]
    fn local_clock_tracks_pause_resume_and_reset() {
        let mut clock = LocalClock::default();
        let t0 = Instant::now();
        clock.reset(true, t0);
        assert_eq!(clock.position_at(t0 + Duration::from_secs(4)), Duration::from_secs(4));

        clock.set_playing(false, t0 + Duration::from_secs(4));
        assert_eq!(clock.position_at(t0 + Duration::from_secs(12)), Duration::from_secs(4));

        clock.set_playing(true, t0 + Duration::from_secs(12));
        assert_eq!(clock.position_at(t0 + Duration::from_secs(15)), Duration::from_secs(7));

        clock.reset(false, t0 + Duration::from_secs(20));
        assert_eq!(clock.position_at(t0 + Duration::from_secs(30)), Duration::ZERO);
    }

    #[test]
    fn engine_handles_intro_interlude_pause_and_real_timeline_override() {
        let mut engine = LyricsEngine::new();
        let key = ("Test".to_owned(), "Artist".to_owned());
        let lines: Arc<[LyricLine]> = Arc::from(vec![
            LyricLine {
                time: Duration::from_secs(5),
                text: "First".into(),
            },
            LyricLine {
                time: Duration::from_secs(10),
                text: String::new(),
            },
            LyricLine {
                time: Duration::from_secs(15),
                text: "Second".into(),
            },
        ]);
        engine.cache.insert(key, Some(lines));

        let t0 = Instant::now();
        // Before intro line -> None, deadline scheduled for 5s minus SMTC_START_LEAD.
        assert_eq!(
            engine.update(true, "Test", "Artist", 1, true, None, t0, t0, || {}),
            None
        );
        assert_eq!(
            engine.next_deadline(),
            Some(t0 + Duration::from_secs(5) - SMTC_START_LEAD + DEADLINE_PAD)
        );

        // At 6s -> "First", deadline scheduled for 10s minus SMTC_START_LEAD.
        assert_eq!(
            engine.update(
                true,
                "Test",
                "Artist",
                1,
                true,
                None,
                t0 + Duration::from_secs(6),
                t0 + Duration::from_secs(6),
                || {},
            ),
            Some("First".into())
        );
        assert_eq!(
            engine.next_deadline(),
            Some(t0 + Duration::from_secs(10) - SMTC_START_LEAD + DEADLINE_PAD)
        );

        // Paused -> None and no deadline.
        assert_eq!(
            engine.update(
                true,
                "Test",
                "Artist",
                1,
                false,
                None,
                t0 + Duration::from_secs(7),
                t0 + Duration::from_secs(7),
                || {},
            ),
            None
        );
        assert_eq!(engine.next_deadline(), None);

        // Resume at 10s (clock elapsed is 7s + SMTC_START_LEAD). Blank interlude via real timeline at 12s -> None.
        let real_tl = Timeline::new(0, 600_000_000, 120_000_000, Duration::ZERO, 0.0);
        assert_eq!(
            engine.update(
                true,
                "Test",
                "Artist",
                1,
                true,
                real_tl,
                t0 + Duration::from_secs(10),
                t0 + Duration::from_secs(10),
                || {},
            ),
            None
        );

        // Real timeline at 16s overrides local clock -> "Second".
        let real_tl = Timeline::new(0, 600_000_000, 160_000_000, Duration::ZERO, 0.0);
        assert_eq!(
            engine.update(
                true,
                "Test",
                "Artist",
                1,
                true,
                real_tl,
                t0 + Duration::from_secs(10),
                t0 + Duration::from_secs(10),
                || {},
            ),
            Some("Second".into())
        );
    }

    #[test]
    fn thumbnail_update_for_same_song_does_not_reset_clock() {
        let mut engine = LyricsEngine::new();
        let key1 = ("Song 1".to_owned(), "Artist".to_owned());
        let key2 = ("Song 2".to_owned(), "Artist".to_owned());
        let lines1: Arc<[LyricLine]> = Arc::from(vec![
            LyricLine {
                time: Duration::from_secs(3),
                text: "Line A".into(),
            },
            LyricLine {
                time: Duration::from_secs(8),
                text: "Line B".into(),
            },
        ]);
        let lines2: Arc<[LyricLine]> = Arc::from(vec![LyricLine {
            time: Duration::from_secs(2),
            text: "Song 2 Line".into(),
        }]);
        engine.cache.insert(key1, Some(lines1));
        engine.cache.insert(key2, Some(lines2));

        let t0 = Instant::now();
        // Initial metadata event starts clock at t0 with SMTC_START_LEAD (0.3s).
        // At t0 + 0.5s (after 0.5s artwork decode), elapsed is 0.8s (< 3s).
        assert_eq!(
            engine.update(
                true,
                "Song 1",
                "Artist",
                7,
                true,
                None,
                t0,
                t0 + Duration::from_millis(500),
                || {},
            ),
            None
        );

        // At t0 + 3.5s a second metadata event arrives (e.g. async thumbnail ready).
        // Same (player_id, title, artist) must NOT reset the clock -> elapsed is 3.8s -> "Line A".
        assert_eq!(
            engine.update(
                true,
                "Song 1",
                "Artist",
                7,
                true,
                None,
                t0 + Duration::from_millis(3500),
                t0 + Duration::from_millis(3500),
                || {},
            ),
            Some("Line A".into())
        );

        // Switching to a new song resets clock to track_started_at + SMTC_START_LEAD.
        // Event at t1, read finished 1.8s later -> elapsed is 2.1s (>= 2.0s) -> "Song 2 Line".
        let t1 = t0 + Duration::from_secs(10);
        assert_eq!(
            engine.update(
                true,
                "Song 2",
                "Artist",
                7,
                true,
                None,
                t1,
                t1 + Duration::from_millis(1800),
                || {},
            ),
            Some("Song 2 Line".into())
        );
    }
}
