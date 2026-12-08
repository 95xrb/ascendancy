use std::os::windows::ffi::OsStrExt;
use std::path::{Path, PathBuf};
use std::sync::OnceLock;

use windows::Win32::Foundation::{COLORREF, HWND, POINT, RECT};
use windows::Win32::Graphics::Dxgi::Common::*;
use windows::Win32::Graphics::Gdi::*;
use windows::Win32::UI::WindowsAndMessaging::{GetClientRect, GetCursorPos};
use windows::core::{PCWSTR, w};

pub(super) const WIDTH: u32 = 388;
pub(super) const HEIGHT: u32 = 332;
pub(super) const ROWS: usize = 8;
const HEADER: i32 = 40;
const TABS_END: i32 = 68;
const ROW_TOP: i32 = 75;
const ROW_HEIGHT: i32 = 22;
const FOOTER: i32 = ROW_TOP + ROW_HEIGHT * ROWS as i32 + 4;
const TABS: [&str; 4] = ["Imagine", "Control", "Avansat", "Sesiune"];
const INSET: i32 = 12;
const TAB_WIDTH: i32 = (WIDTH as i32 - 2 * INSET) / TABS.len() as i32;
const VALUE_LEFT: i32 = 230;
const EDGE: i32 = WIDTH as i32 - INSET;

const BASE: u32 = 0x303446;
const MANTLE: u32 = 0x292c3c;
const CRUST: u32 = 0x232634;
const SURFACE: u32 = 0x414559;
const OUTLINE: u32 = 0x51576d;
const TEXT: u32 = 0xc6d0f5;
const MUTED: u32 = 0xa5adce;
const BLUE: u32 = 0x8caaee;
const MAUVE: u32 = 0xca9ee6;

type Point = (i32, i32);

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub(super) enum Click {
    Close,
    Tab(usize),
    Back,
    Row { slot: usize, direction: i8 },
}

#[derive(Default)]
pub(super) struct Placement {
    position: Option<Point>,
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

    pub(super) fn origin(&self, view: (u32, u32), scale: u32) -> Point {
        let fit = (view.0.saturating_sub(WIDTH * scale) as i32, view.1.saturating_sub(HEIGHT * scale) as i32);
        let margin = (20 * scale) as i32;
        let (x, y) = self.position.unwrap_or((fit.0 - margin, margin));
        (x.clamp(0, fit.0), y.clamp(0, fit.1))
    }

    pub(super) fn pointer(
        &mut self,
        point: Option<Point>,
        down: bool,
        view: (u32, u32),
        scale: u32,
        nested: bool,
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
        let (x, y) = (dx / scale as i32, dy / scale as i32);
        if x >= WIDTH as i32 || y >= HEIGHT as i32 {
            return None;
        }
        if y < HEADER {
            if x >= EDGE - 26 {
                return Some(Click::Close);
            }
            self.drag = Some((dx, dy));
            return None;
        }
        if y < TABS_END && x >= INSET && x < EDGE {
            return if nested { Some(Click::Back) } else {
                let tab = ((x - INSET) / TAB_WIDTH) as usize;
                TABS.get(tab).map(|_| Click::Tab(tab))
            };
        }
        if x >= INSET && x < EDGE && (ROW_TOP..FOOTER - 4).contains(&y) {
            let slot = ((y - ROW_TOP) / ROW_HEIGHT) as usize;
            let direction = if x < VALUE_LEFT { 0 } else if x < VALUE_LEFT + 23 { -1 } else { 1 };
            return Some(Click::Row { slot, direction });
        }
        None
    }
}

pub(super) fn cursor_in_frame(hwnd: HWND, view: (u32, u32)) -> Option<Point> {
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
    let map = |p: i32, client: i32, pixels: u32| (i64::from(p) * i64::from(pixels) / i64::from(client)) as i32;
    Some((map(point.x, area.right, view.0), map(point.y, area.bottom, view.1)))
}

struct Canvas {
    dc: HDC,
    bitmap: HBITMAP,
    old: HGDIOBJ,
    rgb: *mut u32,
    scale: i32,
    pitch: usize,
    font: HFONT,
    small: HFONT,
    title: HFONT,
}

fn rgb(hex: u32) -> COLORREF {
    COLORREF((hex & 0xff00) | ((hex & 0xff) << 16) | (hex >> 16))
}

fn private_font_loaded() -> bool {
    static LOADED: OnceLock<bool> = OnceLock::new();
    *LOADED.get_or_init(|| {
        let Some(home) = std::env::var_os("VICTORY_HOME") else { return false };
        let path = PathBuf::from(home).join("fonts").join("LEMONMILK-Regular.otf");
        let name: Vec<u16> = path.as_os_str().encode_wide().chain([0]).collect();
        // SAFETY: the path is NUL-terminated. FR_PRIVATE leaves the system font list alone.
        unsafe { AddFontResourceExW(PCWSTR::from_raw(name.as_ptr()), FR_PRIVATE, None) > 0 }
    })
}

impl Canvas {
    fn new(scale: u32) -> Option<Self> {
        let scale = scale as i32;
        let (width, height) = (WIDTH as i32 * scale, HEIGHT as i32 * scale);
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
            let lemon = private_font_loaded();
            let family = if lemon { w!("LEMON MILK") } else { w!("Segoe UI") };
            let make = |size: i32, weight: i32| {
                CreateFontW(-size * scale, 0, 0, 0, weight, 0, 0, 0, DEFAULT_CHARSET, OUT_DEFAULT_PRECIS,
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
        RECT { left: x * self.scale, top: y * self.scale, right: right * self.scale, bottom: bottom * self.scale }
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

    fn export(&self, format: DXGI_FORMAT, pitch: usize) -> Vec<u8> {
        // SAFETY: after GDI finishes, the selected DIB holds exactly width * height packed pixels.
        let pixels = unsafe {
            let _ = GdiFlush();
            std::slice::from_raw_parts(self.rgb, self.pitch * HEIGHT as usize * self.scale as usize)
        };
        let mut output = vec![0; pitch * HEIGHT as usize * self.scale as usize];
        let linear = |c: u8| {
            let x = f32::from(c) / 255.0;
            crate::primitive::f32_to_half(if x <= 0.04045 { x / 12.92 } else { ((x + 0.055) / 1.055).powf(2.4) })
        };
        let table: [u16; 256] = if format == DXGI_FORMAT_R16G16B16A16_FLOAT {
            std::array::from_fn(|i| linear(i as u8))
        } else { [0; 256] };
        let wide = |c: u8| (u32::from(c) * 1023 + 127) / 255;
        let bytes = if format == DXGI_FORMAT_R16G16B16A16_FLOAT { 8 } else { 4 };
        for (row, out) in pixels.chunks_exact(self.pitch).zip(output.chunks_exact_mut(pitch)) {
            for (pixel, to) in row.iter().zip(out.chunks_exact_mut(bytes)) {
                let [b, g, r, _] = pixel.to_le_bytes();
                match format {
                    DXGI_FORMAT_B8G8R8A8_UNORM => to.copy_from_slice(&[b, g, r, 255]),
                    DXGI_FORMAT_R10G10B10A2_UNORM => {
                        to.copy_from_slice(&(wide(r) | (wide(g) << 10) | (wide(b) << 20) | 0xc000_0000).to_le_bytes());
                    }
                    DXGI_FORMAT_R16G16B16A16_FLOAT => {
                        for (v, into) in [table[r as usize], table[g as usize], table[b as usize], 0x3c00]
                            .into_iter().zip(to.chunks_exact_mut(2))
                        {
                            into.copy_from_slice(&v.to_le_bytes());
                        }
                    }
                    _ => to.copy_from_slice(&[r, g, b, 255]),
                }
            }
        }
        output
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

pub(super) fn paint(lines: &[String], scale: u32, format: DXGI_FORMAT, pitch: usize, tab: usize, nested: Option<&str>) -> Option<Vec<u8>> {
    let c = Canvas::new(scale)?;
    let (w, h) = (WIDTH as i32, HEIGHT as i32);
    c.fill(0, 0, w, h, OUTLINE);
    c.fill(1, 1, w - 1, h - 1, BASE);
    c.fill(1, 1, w - 1, TABS_END, MANTLE);
    c.fill(INSET, 10, INSET + 3, 31, MAUVE);
    c.text("Setări Xbox", INSET + 13, 1, 200, HEADER - 1, TEXT, c.title, false);
    c.text("Trage de bară", 251, 1, 338, HEADER - 1, MUTED, c.small, true);
    c.fill(EDGE - 24, 9, EDGE, 33, SURFACE);
    c.text("×", EDGE - 24, 9, EDGE, 24, TEXT, c.title, true);
    c.fill(INSET, HEADER - 1, EDGE, HEADER, OUTLINE);
    if let Some(nested) = nested {
        c.text(&format!("‹  Înapoi     /     {nested}"), INSET + 7, HEADER, EDGE, TABS_END - HEADER, BLUE, c.font, false);
    } else {
        for (i, name) in TABS.iter().enumerate() {
            let x = INSET + i as i32 * TAB_WIDTH;
            let active = i == tab;
            if active {
                c.fill(x + 2, HEADER + 3, x + TAB_WIDTH - 2, TABS_END, SURFACE);
                c.fill(x + 2, TABS_END - 2, x + TAB_WIDTH - 2, TABS_END, MAUVE);
            }
            c.text(name, x, HEADER, x + TAB_WIDTH, TABS_END - HEADER, if active { TEXT } else { MUTED }, c.font, true);
        }
    }
    for (i, line) in lines.iter().skip(3).take(ROWS).enumerate() {
        let selected = line.starts_with('>');
        let line = line.get(2..).unwrap_or("").trim_end();
        if line.is_empty() {
            continue;
        }
        let y = ROW_TOP + i as i32 * ROW_HEIGHT;
        if selected {
            c.fill(INSET, y, EDGE, y + ROW_HEIGHT - 1, SURFACE);
            c.fill(INSET, y, INSET + 2, y + ROW_HEIGHT - 1, MAUVE);
        }
        if let Some((label, value)) = line.split_once('\t') {
            c.text(label, INSET + 8, y, VALUE_LEFT - 8, ROW_HEIGHT, TEXT, c.font, false);
            c.fill(VALUE_LEFT, y + 2, EDGE - 4, y + ROW_HEIGHT - 2, CRUST);
            let arrows = nested.is_none() || label == "MOUSE SENSITIVITY";
            if arrows {
                c.text("‹", VALUE_LEFT, y, VALUE_LEFT + 21, ROW_HEIGHT, BLUE, c.title, true);
                c.text("›", EDGE - 23, y, EDGE - 3, ROW_HEIGHT, BLUE, c.title, true);
            }
            c.text(value, VALUE_LEFT + 17, y, EDGE - 18, ROW_HEIGHT, if selected { MAUVE } else { TEXT }, c.small, true);
        } else {
            c.text(line, INSET + 8, y, EDGE - 18, ROW_HEIGHT, TEXT, c.font, false);
            c.text("›", EDGE - 20, y, EDGE - 4, ROW_HEIGHT, BLUE, c.title, true);
        }
    }
    c.fill(1, FOOTER, w - 1, h - 1, MANTLE);
    c.fill(INSET, FOOTER, EDGE, FOOTER + 1, OUTLINE);
    for (row, line) in lines.iter().skip(4 + ROWS).take(3).enumerate() {
        c.text(line, INSET, FOOTER + 4 + row as i32 * 12, EDGE, 12, MUTED, c.small, false);
    }
    if let Some(note) = lines.get(ROWS + 7).filter(|note| !note.is_empty()) {
        c.text(note, INSET, h - 33, EDGE, 15, BLUE, c.small, false);
    }
    c.text(if nested.is_some() { "↑ ↓  Selectează     Enter  Confirmă     Esc  Înapoi" }
        else { "Tab  File     ↑ ↓  Selectează     ← →  Valoare     =  Închide" },
        INSET, h - 18, EDGE, 15, MUTED, c.small, false);
    Some(c.export(format, pitch))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn dragging_uses_header_and_stays_inside_the_frame_at_two_scales() {
        let mut state = Placement { position: Some((90, 55)), ..Placement::default() };
        let view = (1920, 1080);
        assert_eq!(state.pointer(Some((130, 65)), true, view, 2, false, None), None);
        state.pointer(Some((1010, 630)), true, view, 2, false, None);
        assert_eq!(state.origin(view, 2), (970, 416));
        state.pointer(None, false, view, 2, false, None);
        assert_eq!(state.origin((850, 680), 2), (74, 16));
        let (x, y) = state.origin(view, 2);
        assert_eq!(state.pointer(Some((x + 2 * (INSET + TAB_WIDTH + 10), y + 2 * (HEADER + 5))), true, view, 2, false, None), Some(Click::Tab(1)));
    }
}
