//! Controller input read by the host on Linux, for webviews without the Gamepad API
//! (WebKitGTK builds without gamepad support). Uses gilrs, which reads evdev devices,
//! including the virtual controller Steam Input creates in Gaming Mode.
//! Each change is sent to the page as `atlas:gamepad` in the Standard Gamepad layout
//! (buttons 0–16, axes 0–1 with down and right positive), so `gamepad.ts` treats it like a web pad.
use serde::Serialize;

#[cfg_attr(not(target_os = "linux"), allow(dead_code))]
#[derive(Clone, Default, Serialize, PartialEq, Debug)]
pub(crate) struct PadState { pub buttons: Vec<bool>, pub axes: [f32; 2] }

#[cfg(target_os = "linux")]
fn standard_index(button: gilrs::Button) -> Option<usize> {
    use gilrs::Button::*;
    Some(match button {
        South => 0, East => 1, West => 2, North => 3,
        LeftTrigger => 4, RightTrigger => 5, LeftTrigger2 => 6, RightTrigger2 => 7,
        Select => 8, Start => 9, LeftThumb => 10, RightThumb => 11,
        DPadUp => 12, DPadDown => 13, DPadLeft => 14, DPadRight => 15, Mode => 16,
        _ => return None,
    })
}

/// Starts reading controllers and emitting their state to the window. Quietly does nothing when
/// no input devices can be opened; keyboard, touch and the web Gamepad API still work.
#[cfg(target_os = "linux")]
pub(crate) fn start(app: tauri::AppHandle) {
    use tauri::Emitter;
    std::thread::spawn(move || {
        let Ok(mut gilrs) = gilrs::Gilrs::new() else { return };
        let mut states: std::collections::HashMap<gilrs::GamepadId, PadState> = Default::default();
        loop {
            while let Some(gilrs::Event { id, event, .. }) = gilrs.next_event_blocking(None) {
                if event == gilrs::EventType::Disconnected {
                    states.remove(&id);
                    let _ = app.emit("atlas:gamepad", PadState { buttons: vec![false; 17], axes: [0.0; 2] });
                    continue;
                }
                let state = states.entry(id).or_insert_with(|| PadState { buttons: vec![false; 17], axes: [0.0; 2] });
                let before = state.clone();
                match event {
                    gilrs::EventType::ButtonPressed(b, _) => if let Some(i) = standard_index(b) { state.buttons[i] = true },
                    gilrs::EventType::ButtonReleased(b, _) => if let Some(i) = standard_index(b) { state.buttons[i] = false },
                    // gilrs reports up as positive; the Standard Gamepad layout has down positive.
                    gilrs::EventType::AxisChanged(gilrs::Axis::LeftStickX, v, _) => state.axes[0] = v,
                    gilrs::EventType::AxisChanged(gilrs::Axis::LeftStickY, v, _) => state.axes[1] = -v,
                    _ => {}
                }
                if *state != before { let _ = app.emit("atlas:gamepad", state.clone()); }
            }
        }
    });
}

#[cfg(not(target_os = "linux"))]
pub(crate) fn start(_app: tauri::AppHandle) {}
