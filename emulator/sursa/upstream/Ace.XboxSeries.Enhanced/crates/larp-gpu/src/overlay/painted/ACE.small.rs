//! The small performance panel: one line in the style of the others, the frame rate (and with frame
//! generation the rate shown), then unless hidden the frame time and the 1 % low.

use super::super::{ace, panels::{self, Part}};
use super::canvas::{Align, Canvas, Face};
use super::paint::{O_CYAN, O_LABEL, O_WHITE, Snapshot};

/// The reference's height: layouts are drawn for a screen of this many pixels and scaled to the
/// screen's own.
const REF_H: f32 = 941.0;

/// Reference units to pixels for a screen `height` high.
pub(super) fn scale(height: u32) -> f32 {
    (height as f32 / REF_H).max(0.5)
}

/// The small panel: one line in the medium panel's style, the frame rate (and with frame
/// generation the rate shown), then unless hidden the frame time and the 1 % low.
pub(super) fn paint(s: &Snapshot, height: u32, ace_theme: bool) -> Canvas {
    let k = scale(height) * panels::scale();
    let [text, label, generated] = if ace_theme {
        [ace::rgb(ace::TEXT), ace::rgb(ace::MUTED), ace::rgb(ace::BLUE)]
    } else {
        [O_WHITE, O_LABEL, O_CYAN]
    };
    let mut parts: Vec<(String, i32, [u8; 3])> = vec![
        (format!("{:.0}", s.fps), 600, text),
        ("FPS".into(), 400, label),
    ];
    if s.generation.0 > 1 {
        parts.push(("FG".into(), 400, label));
        parts.push((format!("{:.0}", s.screen_fps), 600, generated));
    }
    if panels::shows(Part::SmallDetail) {
        parts.push((format!("{:.1}", s.frame_ms), 600, text));
        parts.push(("ms".into(), 400, label));
        if s.counted {
            parts.push(("1%".into(), 400, label));
            parts.push((format!("{:.0}", s.low1_fps), 600, text));
        }
    }
    let (size, pad, tall): (f32, f32, f32) = if ace_theme { (11.5, 10.0, 24.0) } else { (18.0, 14.0, 34.0) };
    let gaps: Vec<f32> = parts
        .iter()
        .enumerate()
        .map(|(i, p)| {
            if i == 0 {
                0.0
            } else if p.1 == 600
                && parts[i - 1].1 == 400
                && parts[i - 1].0 != "FG"
                && parts[i - 1].0 != "1%"
            {
                14.0
            } else {
                6.0
            }
        })
        .collect();
    // Drawn on a wide picture first, then cut to what it took: the same room at both ends.
    let h = (tall * k).ceil() as u32;
    let mut c = Canvas::new((1400.0 * k).ceil() as u32, h);
    c.k = k;
    if ace_theme {
        c.face = Face::Ace;
    }
    let mut x = pad;
    for (i, (t, weight, colour)) in parts.iter().enumerate() {
        x += gaps[i];
        // (Each text's middle on the box's: the figures are drawn larger than the size asked,
        // `canvas::FIGURES`, and Bahnschrift sits a little lower in its cell.)
        let (drawn, lift) = if !ace_theme && *weight >= 600 {
            (size * super::canvas::FIGURES, 1.5)
        } else {
            (size, 0.0)
        };
        let mid = tall / 2.0 - lift;
        x += c.text(
            x * k,
            (mid - drawn * 0.62) * k,
            size * k,
            *weight,
            *colour,
            if ace_theme { 0.63 } else { 1.0 },
            Align::Left,
            t,
        ) / k;
    }
    let w = (((x + pad) * k).ceil() as u32).min(c.w);
    let mut out = Canvas::new(w, h);
    out.k = k;
    for row in 0..h {
        let from = (row * c.w * 4) as usize;
        let to = (row * w * 4) as usize;
        out.px[to..to + (w * 4) as usize].copy_from_slice(&c.px[from..from + (w * 4) as usize]);
    }
    out
}
