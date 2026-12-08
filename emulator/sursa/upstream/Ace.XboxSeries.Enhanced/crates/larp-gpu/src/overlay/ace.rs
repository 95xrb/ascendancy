//! Shared colours and font for the overlays shown in the ACE desktop player.

use std::os::windows::ffi::OsStrExt;
use std::path::PathBuf;
use std::sync::OnceLock;

pub const BASE: u32 = 0x303446;
pub const MANTLE: u32 = 0x292c3c;
pub const CRUST: u32 = 0x232634;
pub const SURFACE: u32 = 0x414559;
pub const OUTLINE: u32 = 0x51576d;
pub const TEXT: u32 = 0xc6d0f5;
pub const MUTED: u32 = 0xa5adce;
pub const BLUE: u32 = 0x8caaee;
pub const MAUVE: u32 = 0xca9ee6;

pub(crate) const fn rgb(hex: u32) -> [u8; 3] {
    [(hex >> 16) as u8, (hex >> 8) as u8, hex as u8]
}

pub fn embedded() -> bool {
    !crate::ace_parent().0.is_null()
}

pub fn runtime_home() -> Option<PathBuf> {
    std::env::var_os("UCE_XBOX_HOME").map(PathBuf::from).or_else(|| {
        std::env::var_os("LOCALAPPDATA").map(|base| PathBuf::from(base).join("UCE").join("XboxSeries"))
    })
}

pub fn font_family() -> &'static str {
    static FAMILY: OnceLock<&'static str> = OnceLock::new();
    FAMILY.get_or_init(|| {
        use windows_sys::Win32::Graphics::Gdi::{AddFontResourceExW, FR_PRIVATE};
        let Some(home) = runtime_home() else { return "Segoe UI" };
        let path = home.join("fonts").join("LEMONMILK-Regular.otf");
        let name: Vec<u16> = path.as_os_str().encode_wide().chain([0]).collect();
        // SAFETY: the path is terminated and the font stays private to this process.
        if unsafe { AddFontResourceExW(name.as_ptr(), FR_PRIVATE, std::ptr::null()) } > 0 {
            "LEMON MILK"
        } else {
            "Segoe UI"
        }
    })
}
