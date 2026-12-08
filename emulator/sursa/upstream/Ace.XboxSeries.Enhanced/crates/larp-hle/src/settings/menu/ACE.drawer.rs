use std::path::Path;

use larp_gpu::overlay::ace::{self, BASE, BLUE, CRUST, MANTLE, MAUVE, MUTED, OUTLINE, SURFACE, TEXT};

use windows::Win32::Foundation::{COLORREF, HWND, POINT, RECT};
use windows::Win32::Graphics::Gdi::*;
use windows::Win32::UI::WindowsAndMessaging::{GetClientRect, GetCursorPos};
use windows::core::w;

pub(super) const WIDTH: u32 = 592;
pub(super) const HEIGHT: u32 = 442;
pub(super) const ROWS: usize = 12;
const HEADER: i32 = 44;
const TABS_END: i32 = 72;
const ROW_TOP: i32 = 80;
const ROW_HEIGHT: i32 = 24;
const FOOTER: i32 = ROW_TOP + ROW_HEIGHT * ROWS as i32 + 4;
pub(super) const TABS: [&str; 4] = ["Imagine", "Control", "Avansat", "Sesiune"];
const INSET: i32 = 12;
const TAB_WIDTH: i32 = (WIDTH as i32 - 2 * INSET) / TABS.len() as i32;
const VALUE_LEFT: i32 = 355;
const EDGE: i32 = WIDTH as i32 - INSET;
const FPS_LEFT: i32 = EDGE - 157;
const FPS_RIGHT: i32 = EDGE - 34;

type Point = (i32, i32);

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub(super) enum Click {
    Close,
    ToggleFps,
    Tab(usize),
    Row { slot: usize, direction: i8 },
}

#[derive(Default)]
pub(super) struct Placement {
    pub(super) position: Option<Point>,
    drag: Option<Point>,
    down: bool,
}

impl Placement {
    pub(super) fn read(path: Option<&Path>) -> Self {
        let position = path.and_then(|p| std::fs::read_to_string(p).ok()).and_then(|text| {
            let mut fields = text.split_whitespace();
            Some((fields.next()?.parse().ok()?, fields.next()?.parse().ok()?))
        });
        Self { position, ..Self::default() }
    }

    pub(super) fn finish(&mut self, path: Option<&Path>) {
        if self.drag.take().is_some()
            && let Some((x, y)) = self.position
            && let Some(file) = path
            && let Err(error) = std::fs::write(file, format!("{x} {y}\n"))
        {
            tracing::debug!(%error, "could not save settings panel position");
        }
    }

    pub(super) fn origin(&self, view: (u32, u32), scale: f32) -> Point {
        let (width, height) = dimensions(scale);
        let fit = (view.0.saturating_sub(width) as i32, view.1.saturating_sub(height) as i32);
        let margin = 20;
        let (x, y) = self.position.unwrap_or((fit.0 - margin, margin));
        (x.clamp(0, fit.0), y.clamp(0, fit.1))
    }

    pub(super) fn pointer(
        &mut self,
        point: Option<Point>,
        down: bool,
        view: (u32, u32),
        scale: f32,
        path: Option<&Path>,
    ) -> Option<Click> {
        let pressed = down && !self.down;
        self.down = down;
        if !down || point.is_none() {
            self.finish(path);
            return None;
        }
        let (x, y) = point?;
        if let Some((dx, dy)) = self.drag {
            self.position = Some((x.saturating_sub(dx), y.saturating_sub(dy)));
            self.position = Some(self.origin(view, scale));
            return None;
        }
        if !pressed {
            return None;
        }
        let (left, top) = self.origin(view, scale);
        let (dx, dy) = (x - left, y - top);
        if dx < 0 || dy < 0 {
            return None;
        }
        let (x, y) = ((dx as f32 / scale) as i32, (dy as f32 / scale) as i32);
        if x >= WIDTH as i32 || y >= HEIGHT as i32 {
            return None;
        }
        if y < HEADER {
            if x >= EDGE - 26 {
                return Some(Click::Close);
            }
            if (FPS_LEFT..FPS_RIGHT).contains(&x) && (9..HEADER - 9).contains(&y) {
                return Some(Click::ToggleFps);
            }
            self.drag = Some((dx, dy));
            return None;
        }
        if y < TABS_END && x >= INSET && x < EDGE {
            let tab = ((x - INSET) / TAB_WIDTH) as usize;
            return TABS.get(tab).map(|_| Click::Tab(tab));
        }
        if x >= INSET && x < EDGE && (ROW_TOP..FOOTER - 4).contains(&y) {
            let slot = ((y - ROW_TOP) / ROW_HEIGHT) as usize;
            let direction = if x < VALUE_LEFT { 0 } else if x < VALUE_LEFT + 23 { -1 } else { 1 };
            return Some(Click::Row { slot, direction });
        }
        None
    }
}

pub(super) fn scale_for(width: u32, height: u32) -> f32 {
    (height as f32 / 1080.0).clamp(0.75, 1.8)
        .min(width as f32 / WIDTH as f32)
        .min(height as f32 / HEIGHT as f32)
}

fn dimensions(scale: f32) -> (u32, u32) {
    ((WIDTH as f32 * scale).round() as u32, (HEIGHT as f32 * scale).round() as u32)
}

pub(super) fn client(hwnd: HWND) -> Option<((u32, u32), Point)> {
    if hwnd.0.is_null() {
        return None;
    }
    let mut point = POINT::default();
    let mut area = RECT::default();
    // SAFETY: plain queries with output parameters that live across the calls.
    unsafe {
        GetCursorPos(&mut point).ok()?;
        if !ScreenToClient(hwnd, &mut point).as_bool() {
            return None;
        }
        GetClientRect(hwnd, &mut area).ok()?;
    }
    if area.right <= 0 || area.bottom <= 0 {
        return None;
    }
    Some(((area.right as u32, area.bottom as u32), (point.x, point.y)))
}

struct Canvas {
    dc: HDC,
    bitmap: HBITMAP,
    old: HGDIOBJ,
    rgb: *mut u32,
    scale: f32,
    pitch: usize,
    font: HFONT,
    small: HFONT,
    title: HFONT,
}

fn rgb(hex: u32) -> COLORREF {
    COLORREF((hex & 0xff00) | ((hex & 0xff) << 16) | (hex >> 16))
}

impl Canvas {
    fn new(scale: f32) -> Option<Self> {
        let (width, height) = dimensions(scale);
        let (width, height) = (width as i32, height as i32);
        let info = BITMAPINFO {
            bmiHeader: BITMAPINFOHEADER {
                biSize: size_of::<BITMAPINFOHEADER>() as u32,
                biWidth: width,
                biHeight: -height,
                biPlanes: 1,
                biBitCount: 32,
                biCompression: BI_RGB.0,
                ..Default::default()
            },
            ..Default::default()
        };
        // SAFETY: a private DC and bitmap. Selected objects are restored before deletion.
        unsafe {
            let dc = CreateCompatibleDC(None);
            if dc.is_invalid() {
                return None;
            }
            let mut pixels = std::ptr::null_mut();
            let Ok(bitmap) = CreateDIBSection(Some(dc), &info, DIB_RGB_COLORS, &mut pixels, None, 0) else {
                let _ = DeleteDC(dc);
                return None;
            };
            if pixels.is_null() {
                let _ = DeleteObject(bitmap.into());
                let _ = DeleteDC(dc);
                return None;
            }
            let old = SelectObject(dc, bitmap.into());
            let lemon = ace::font_family() == "LEMON MILK";
            let family = if lemon { w!("LEMON MILK") } else { w!("Segoe UI") };
            let make = |size: i32, weight: i32| {
                CreateFontW(-((size as f32 * scale).round() as i32).max(1), 0, 0, 0, weight, 0, 0, 0, DEFAULT_CHARSET, OUT_DEFAULT_PRECIS,
                    CLIP_DEFAULT_PRECIS, ANTIALIASED_QUALITY, 0, family)
            };
            let (font, small, title) = if lemon {
                (make(12, 400), make(10, 400), make(15, 400))
            } else {
                (make(13, 500), make(11, 400), make(16, 650))
            };
            SetBkMode(dc, TRANSPARENT);
            Some(Self { dc, bitmap, old, rgb: pixels.cast(), scale, pitch: width as usize, font, small, title })
        }
    }

    fn rect(&self, x: i32, y: i32, right: i32, bottom: i32) -> RECT {
        let pixel = |v| (v as f32 * self.scale).round() as i32;
        RECT { left: pixel(x), top: pixel(y), right: pixel(right), bottom: pixel(bottom) }
    }

    fn fill(&self, x: i32, y: i32, right: i32, bottom: i32, color: u32) {
        // SAFETY: a private DC, using the stock brush with a DC-local color.
        unsafe {
            SetDCBrushColor(self.dc, rgb(color));
            FillRect(self.dc, &self.rect(x, y, right, bottom), HBRUSH(GetStockObject(DC_BRUSH).0));
        }
    }

    fn text(&self, value: &str, x: i32, y: i32, right: i32, height: i32, color: u32, face: HFONT, center: bool) {
        if value.is_empty() {
            return;
        }
        let mut text: Vec<u16> = value.encode_utf16().collect();
        let mut area = self.rect(x, y, right, y + height);
        // SAFETY: the text and rectangle outlive DrawText, and the font is restored after use.
        unsafe {
            let old = SelectObject(self.dc, face.into());
            SetTextColor(self.dc, rgb(color));
            DrawTextW(self.dc, &mut text, &mut area,
                DT_SINGLELINE | DT_VCENTER | DT_END_ELLIPSIS | DT_NOPREFIX | if center { DT_CENTER } else { DT_LEFT });
            SelectObject(self.dc, old);
        }
    }

    fn pixels(&self) -> Vec<[u8; 3]> {
        // SAFETY: the private DIB holds exactly width * height packed pixels.
        let pixels = unsafe {
            let _ = GdiFlush();
            std::slice::from_raw_parts(self.rgb, self.pitch * dimensions(self.scale).1 as usize)
        };
        pixels.iter().map(|pixel| {
            let [b, g, r, _] = pixel.to_le_bytes();
            [r, g, b]
        }).collect()
    }

}

impl Drop for Canvas {
    fn drop(&mut self) {
        // SAFETY: all objects were made by this canvas, apart from the restored original bitmap.
        unsafe {
            SelectObject(self.dc, self.old);
            let _ = DeleteObject(self.bitmap.into());
            for font in [self.font, self.small, self.title] {
                let _ = DeleteObject(font.into());
            }
            let _ = DeleteDC(self.dc);
        }
    }
}

pub(super) struct Row {
    pub label: String,
    pub value: String,
    pub selected: bool,
    pub arrows: bool,
}

pub(super) fn paint(rows: &[Row], view: (u32, u32), tab: usize, footer: &str, hint: &str, fps_on: bool)
    -> Option<(u32, u32, Vec<[u8; 3]>)>
{
    let (width, height) = view;
    if width == 0 || height == 0 {
        return None;
    }
    let scale = scale_for(width, height);
    let c = Canvas::new(scale)?;
    let (w, h) = (WIDTH as i32, HEIGHT as i32);
    c.fill(0, 0, w, h, OUTLINE);
    c.fill(1, 1, w - 1, h - 1, BASE);
    c.fill(1, 1, w - 1, TABS_END, MANTLE);
    c.fill(INSET, 10, INSET + 3, 31, MAUVE);
    c.text("Setări Xbox", INSET + 13, 1, 200, HEADER - 1, TEXT, c.title, false);
    c.fill(FPS_LEFT, 9, FPS_RIGHT, HEADER - 9, SURFACE);
    c.text(if fps_on { "FPS · Pornit" } else { "FPS · Oprit" }, FPS_LEFT, 9, FPS_RIGHT,
        HEADER - 18, if fps_on { MAUVE } else { TEXT }, c.font, true);
    c.fill(EDGE - 24, 9, EDGE, 33, SURFACE);
    c.text("×", EDGE - 24, 9, EDGE, 24, TEXT, c.title, true);
    c.fill(INSET, HEADER - 1, EDGE, HEADER, OUTLINE);
    for (i, name) in TABS.iter().enumerate() {
        let x = INSET + i as i32 * TAB_WIDTH;
        let active = i == tab;
        if active {
            c.fill(x + 2, HEADER + 3, x + TAB_WIDTH - 2, TABS_END, SURFACE);
            c.fill(x + 2, TABS_END - 2, x + TAB_WIDTH - 2, TABS_END, MAUVE);
        }
        c.text(name, x, HEADER, x + TAB_WIDTH, TABS_END - HEADER, if active { TEXT } else { MUTED }, c.font, true);
    }
    for (i, row) in rows.iter().enumerate() {
        let y = ROW_TOP + i as i32 * ROW_HEIGHT;
        if row.selected {
            c.fill(INSET, y, EDGE, y + ROW_HEIGHT - 1, SURFACE);
            c.fill(INSET, y, INSET + 2, y + ROW_HEIGHT - 1, MAUVE);
        }
        c.text(&row.label, INSET + 8, y, VALUE_LEFT - 8, ROW_HEIGHT, TEXT, c.font, false);
        c.fill(VALUE_LEFT, y + 2, EDGE - 4, y + ROW_HEIGHT - 2, CRUST);
        let (left, right) = if row.arrows {
            c.text("‹", VALUE_LEFT, y, VALUE_LEFT + 21, ROW_HEIGHT, BLUE, c.title, true);
            c.text("›", EDGE - 23, y, EDGE - 3, ROW_HEIGHT, BLUE, c.title, true);
            (VALUE_LEFT + 17, EDGE - 18)
        } else {
            (VALUE_LEFT + 5, EDGE - 8)
        };
        c.text(&row.value, left, y, right, ROW_HEIGHT, if row.selected { MAUVE } else { TEXT }, c.small, true);
    }
    c.fill(1, FOOTER, w - 1, h - 1, MANTLE);
    c.fill(INSET, FOOTER, EDGE, FOOTER + 1, OUTLINE);
    c.text(footer, INSET, FOOTER + 8, EDGE, 16, BLUE, c.small, false);
    c.text(hint, INSET, h - 20, EDGE, 15, MUTED, c.small, false);
    let (width, height) = dimensions(scale);
    Some((width, height, c.pixels()))

}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn dragging_uses_header_and_stays_inside_the_frame_at_two_scales() {
        let mut state = Placement { position: Some((90, 55)), ..Placement::default() };
        let view = (1920, 1080);
        let scale = 1.5;
        assert_eq!(state.pointer(Some((130, 65)), true, view, scale, None), None);
        state.pointer(Some((1010, 630)), true, view, scale, None);
        assert_eq!(state.origin(view, scale), (970, 417));
        state.pointer(None, false, view, scale, None);
        let small = (400, 300);
        let (w, h) = dimensions(scale_for(small.0, small.1));
        assert!(w <= small.0 && h <= small.1);
        let (x, y) = state.origin(view, scale);
        let pixel = |n: i32| (n as f32 * scale).round() as i32;
        assert_eq!(state.pointer(Some((x + pixel(INSET + TAB_WIDTH + 10), y + pixel(HEADER + 5))),
            true, view, scale, None), Some(Click::Tab(1)));
        state.pointer(None, false, view, scale, None);
        assert_eq!(state.pointer(Some((x + pixel((FPS_LEFT + FPS_RIGHT) / 2), y + pixel(18))),
            true, view, scale, None), Some(Click::ToggleFps));
        assert!(state.drag.is_none());
    }
}
