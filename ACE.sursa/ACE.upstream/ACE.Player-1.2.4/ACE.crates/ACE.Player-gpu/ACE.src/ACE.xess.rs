//! Intel XeSS Super Resolution through the SDK's public D3D12 API.

use std::ffi::{CStr, c_void};
use std::path::PathBuf;
use std::sync::{Arc, Mutex, OnceLock};

use windows::core::Interface;
use windows::Win32::Graphics::Direct3D12::ID3D12Resource;
use windows_sys::Win32::System::LibraryLoader::{GetProcAddress, LOAD_WITH_ALTERED_SEARCH_PATH, LoadLibraryExW};

type Handle = *mut c_void;

// DLL structures from the XeSS SDK's xess_d3d12.h (version 3.0.2).
#[repr(C)]
#[derive(Default)]
struct Init {
    output: [u32; 2],
    quality: i32,
    flags: u32,
    creation_node_mask: u32,
    visible_node_mask: u32,
    buffer_heap: Handle,
    buffer_offset: u64,
    texture_heap: Handle,
    texture_offset: u64,
    pipeline_library: Handle,
}

#[repr(C)]
#[derive(Default)]
struct Execute {
    color: Handle,
    velocity: Handle,
    depth: Handle,
    exposure_texture: Handle,
    responsive_mask: Handle,
    output: Handle,
    jitter: [f32; 2],
    exposure: f32,
    reset: u32,
    input: [u32; 2],
    bases: [[u32; 2]; 6],
    descriptor_heap: Handle,
    descriptor_offset: u32,
}

const _: () = {
    assert!(std::mem::size_of::<Init>() == 64);
    assert!(std::mem::offset_of!(Execute, descriptor_heap) == 120);
    assert!(std::mem::size_of::<Execute>() == 136);
};

const HIGH_RES_MV: u32 = 1 << 0;
const INVERTED_DEPTH: u32 = 1 << 1;
const EXPOSURE_TEXTURE: u32 = 1 << 2;
const LDR_COLOR: u32 = 1 << 6;
const JITTERED_MV: u32 = 1 << 7;
const AUTO_EXPOSURE: u32 = 1 << 8;

type InputRange = unsafe extern "C" fn(Handle, *const [u32; 2], i32,
    *mut [u32; 2], *mut [u32; 2], *mut [u32; 2]) -> i32;

struct Api {
    create: unsafe extern "C" fn(Handle, *mut Handle) -> i32,
    destroy: unsafe extern "C" fn(Handle) -> i32,
    init: unsafe extern "C" fn(Handle, *const Init) -> i32,
    execute: unsafe extern "C" fn(Handle, Handle, *const Execute) -> i32,
    input_range: InputRange,
    velocity_scale: unsafe extern "C" fn(Handle, f32, f32) -> i32,
    exposure_multiplier: unsafe extern "C" fn(Handle, f32) -> i32,
    version: unsafe extern "C" fn(*mut [u16; 4]) -> i32,
}

static PREPARED: OnceLock<Result<(Api, String), String>> = OnceLock::new();

pub(crate) fn ready() -> bool {
    PREPARED.get().is_some_and(Result::is_ok)
}

pub(crate) fn prepare() -> Result<String, String> {
    PREPARED.get_or_init(load).as_ref().map(|(_, version)| version.clone()).map_err(Clone::clone)
}

fn load() -> Result<(Api, String), String> {
    let path = std::env::var_os("ACE_XESS_PATH").filter(|p| !p.is_empty()).map(PathBuf::from)
        .map_or_else(|| std::env::current_exe().map(|exe| exe.with_file_name("xess")), Ok)
        .map_err(|error| error.to_string())?.join("libxess.dll");
    if !path.is_file() {
        return Err(format!("no XeSS runtime at {}", path.display()));
    }
    use std::os::windows::ffi::OsStrExt;
    let wide: Vec<u16> = path.as_os_str().encode_wide().chain([0]).collect();
    // SAFETY: the absolute DLL path is terminated and the module stays loaded for this process.
    let module = unsafe { LoadLibraryExW(wide.as_ptr(), std::ptr::null_mut(), LOAD_WITH_ALTERED_SEARCH_PATH) };
    if module.is_null() {
        return Err(format!("could not load {}: {}", path.display(), std::io::Error::last_os_error()));
    }
    let symbol = |name: &CStr| unsafe { GetProcAddress(module, name.as_ptr().cast()) }
        .ok_or_else(|| format!("XeSS runtime is missing {}", name.to_string_lossy()));
    // SAFETY: each function pointer has the signature of the corresponding SDK export.
    let api = unsafe {
        Api {
            create: std::mem::transmute(symbol(c"xessD3D12CreateContext")?),
            destroy: std::mem::transmute(symbol(c"xessDestroyContext")?),
            init: std::mem::transmute(symbol(c"xessD3D12Init")?),
            execute: std::mem::transmute(symbol(c"xessD3D12Execute")?),
            input_range: std::mem::transmute(symbol(c"xessGetOptimalInputResolution")?),
            velocity_scale: std::mem::transmute(symbol(c"xessSetVelocityScale")?),
            exposure_multiplier: std::mem::transmute(symbol(c"xessSetExposureMultiplier")?),
            version: std::mem::transmute(symbol(c"xessGetVersion")?),
        }
    };
    let probe = new_handle(&api)?;
    let mut version = [0; 4];
    // SAFETY: a live XeSS context and a correctly sized version buffer.
    unsafe { (api.destroy)(probe); (api.version)(&mut version); }
    Ok((api, format!("XeSS-SR {}.{}.{}", version[0], version[1], version[2])))
}

fn new_handle(api: &Api) -> Result<Handle, String> {
    let host = crate::host::host().ok_or("no host D3D12 device")?;
    let mut handle = std::ptr::null_mut();
    // SAFETY: the host device outlives the context and the SDK writes the handle once.
    let result = unsafe { (api.create)(host.device.as_raw(), &mut handle) };
    if result < 0 || handle.is_null() { Err(format!("could not create XeSS D3D12 context ({result})")) }
    else { Ok(handle) }
}

struct Feature {
    handle: usize,
    api: &'static Api,
    output: [u32; 2],
    flags: u32,
    minimum: [u32; 2],
    maximum: [u32; 2],
}

fn contains(input: [u32; 2], minimum: [u32; 2], maximum: [u32; 2]) -> bool {
    (0..2).all(|axis| minimum[axis] <= input[axis] && input[axis] <= maximum[axis])
}

impl Feature {
    fn new(input: [u32; 2], output: [u32; 2], flags: u32) -> Result<Self, String> {
        let (api, _) = PREPARED.get().and_then(|prepared| prepared.as_ref().ok()).ok_or("XeSS is unavailable")?;
        let handle = new_handle(api)?;
        let mut feature = Self { handle: handle as usize, api, output, flags, minimum: [0; 2], maximum: [0; 2] };
        let mut best: Option<(u32, i32, [u32; 2], [u32; 2])> = None;
        for quality in 100..=106 {
            let (mut optimal, mut min, mut max) = ([0; 2], [0; 2], [0; 2]);
            // SAFETY: the SDK writes three two-dimensional sizes for a live context.
            let code = unsafe { (api.input_range)(handle, &output, quality, &mut optimal, &mut min, &mut max) };
            if code < 0 || !contains(input, min, max) {
                continue;
            }
            let distance = input[0].abs_diff(optimal[0]) + input[1].abs_diff(optimal[1]);
            if best.is_none_or(|(closest, ..)| distance < closest) {
                best = Some((distance, quality, min, max));
            }
        }
        let (_, quality, minimum, maximum) = best.ok_or_else(|| format!("XeSS has no preset for {input:?} → {output:?}"))?;
        let params = Init { output, quality, flags, ..Default::default() };
        // SAFETY: a new context without any in-flight commands and valid SDK initialization parameters.
        let code = unsafe { (api.init)(handle, &params) };
        if code < 0 { return Err(format!("XeSS initialization failed ({code})")); }
        feature.minimum = minimum;
        feature.maximum = maximum;
        tracing::info!(?input, ?output, quality, "XeSS-SR: D3D12 context initialized");
        Ok(feature)
    }
}

impl Drop for Feature {
    fn drop(&mut self) {
        // SAFETY: the host lists each keep a share alive until their work has completed.
        unsafe { (self.api.destroy)(self.handle as Handle); }
    }
}

#[derive(Default)]
pub(crate) struct Context {
    state: Mutex<State>,
}

#[derive(Default)]
struct State {
    feature: Option<Arc<Feature>>,
    refused: Option<([u32; 2], [u32; 2], u32)>,
    invoked: bool,
}

pub(crate) struct Frame<'a> {
    pub resources: &'a [Option<&'a ID3D12Resource>],
    pub input: [u32; 2],
    pub output: [u32; 2],
    pub jitter: [f32; 2],
    pub vectors_scale: [f32; 2],
    pub pre_exposure: f32,
    pub reset: bool,
    pub title_flags: u32,
}

impl Context {
    pub(crate) fn execute(&self, list: &crate::host::HostList, frame: Frame<'_>) -> u32 {
        let hdr = frame.title_flags & 1 != 0;
        let auto = hdr && frame.title_flags & (1 << 5) != 0;
        let exposure_texture = hdr && !auto && frame.resources[3].is_some();
        let flags = (if hdr { 0 } else { LDR_COLOR })
            | (if auto { AUTO_EXPOSURE } else { 0 })
            | (if exposure_texture { EXPOSURE_TEXTURE } else { 0 })
            | (if frame.title_flags & (1 << 1) != 0 { HIGH_RES_MV } else { 0 })
            | (if frame.title_flags & (1 << 2) != 0 { JITTERED_MV } else { 0 })
            | (if frame.title_flags & (1 << 3) != 0 { INVERTED_DEPTH } else { 0 });
        let mut state = self.state.lock().unwrap_or_else(|e| e.into_inner());
        if !state.feature.as_ref().is_some_and(|feature| feature.output == frame.output && feature.flags == flags
            && contains(frame.input, feature.minimum, feature.maximum))
        {
            let request = (frame.input, frame.output, flags);
            if state.refused == Some(request) { return crate::ffx::ERROR; }
            match Feature::new(frame.input, frame.output, flags) {
                Ok(feature) => {
                    state.feature = Some(Arc::new(feature));
                    state.refused = None;
                    state.invoked = false;
                }
                Err(error) => {
                    tracing::error!(%error, "XeSS-SR could not initialize for this frame size");
                    state.refused = Some(request);
                    return crate::ffx::ERROR;
                }
            }
        }
        let feature = state.feature.as_ref().expect("checked or made above").clone();
        let as_raw = |index: usize| frame.resources[index].map_or(std::ptr::null_mut(), Interface::as_raw);
        let (color, velocity, depth, output) = (as_raw(0), as_raw(2), as_raw(1), as_raw(6));
        let velocity_scale = frame.vectors_scale.map(|scale| if scale.is_finite() && scale != 0.0 { scale } else { 1.0 });
        let exposure_multiplier = if hdr && frame.pre_exposure.is_finite() && frame.pre_exposure > 0.0 {
            frame.pre_exposure.recip()
        } else { 1.0 };
        let params = Execute {
            color, velocity, depth, output,
            exposure_texture: if exposure_texture { as_raw(3) } else { std::ptr::null_mut() },
            jitter: frame.jitter,
            exposure: 1.0,
            reset: u32::from(frame.reset || !state.invoked),
            input: frame.input,
            ..Default::default()
        };
        let handle = feature.handle as Handle;
        let api = feature.api;
        // SAFETY: the context is serialized here, and all textures and the list are live host D3D12 objects.
        let result = unsafe {
            (api.velocity_scale)(handle, velocity_scale[0], velocity_scale[1]);
            (api.exposure_multiplier)(handle, exposure_multiplier);
            (api.execute)(handle, list.list.as_raw(), &params)
        };
        list.hold(Box::new(feature));
        if result >= 0 && !state.invoked {
            tracing::info!("XeSS-SR: recorded the first upscaling dispatch");
        }
        state.invoked = result >= 0;
        if result >= 0 { crate::ffx::OK } else { result as u32 }
    }
}
