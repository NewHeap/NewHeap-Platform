use serde::{Deserialize, Serialize};
use wasm_bindgen::prelude::*;

const MAX_EDGE: u32 = 4096;
const MAX_HISTORY: usize = 100;

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct Annotation {
    pub kind: String,
    pub text: String,
    pub color: String,
    pub x: f64,
    pub y: f64,
    pub width: f64,
    pub height: f64,
    pub size: f64,
    #[serde(default)]
    pub angle: f64,
    #[serde(default)]
    pub points: Vec<[f64; 2]>,
    #[serde(default)]
    pub fit_text: bool,
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct Region {
    pub kind: String,
    pub rect: [f64; 4],
    pub strength: f64,
}

fn one() -> f64 {
    1.0
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", deny_unknown_fields)]
pub struct Edit {
    pub version: u32,
    pub crop: [f64; 4],
    pub rotation: u32,
    pub flip_x: bool,
    pub flip_y: bool,
    pub brightness: f64,
    pub contrast: f64,
    pub saturation: f64,
    pub sepia: f64,
    pub vignette: f64,
    pub output_width: u32,
    pub trim_start: f64,
    pub trim_end: f64,
    pub volume: f64,
    pub annotations: Vec<Annotation>,
    #[serde(default)]
    pub straighten: f64,
    #[serde(default)]
    pub exposure: f64,
    #[serde(default)]
    pub temperature: f64,
    #[serde(default)]
    pub tint: f64,
    #[serde(default)]
    pub shadows: f64,
    #[serde(default)]
    pub highlights: f64,
    #[serde(default = "one")]
    pub gamma: f64,
    #[serde(default)]
    pub regions: Vec<Region>,
}

impl Default for Edit {
    fn default() -> Self {
        Self {
            version: 1,
            crop: [0.0, 0.0, 1.0, 1.0],
            rotation: 0,
            flip_x: false,
            flip_y: false,
            brightness: 1.0,
            contrast: 1.0,
            saturation: 1.0,
            sepia: 0.0,
            vignette: 0.0,
            output_width: 1280,
            trim_start: 0.0,
            trim_end: 0.0,
            volume: 1.0,
            annotations: Vec::new(),
            straighten: 0.0,
            exposure: 0.0,
            temperature: 0.0,
            tint: 0.0,
            shadows: 0.0,
            highlights: 0.0,
            gamma: 1.0,
            regions: Vec::new(),
        }
    }
}

fn between(value: f64, min: f64, max: f64) -> bool {
    value.is_finite() && value >= min && value <= max
}

impl Edit {
    pub fn validate(&self) -> Result<(), &'static str> {
        if self.version != 1 {
            return Err("unsupported-version");
        }
        let [x, y, w, h] = self.crop;
        if !between(x, 0.0, 1.0)
            || !between(y, 0.0, 1.0)
            || !between(w, 0.01, 1.0)
            || !between(h, 0.01, 1.0)
            || x + w > 1.000001
            || y + h > 1.000001
        {
            return Err("invalid-crop");
        }
        if ![0, 90, 180, 270].contains(&self.rotation)
            || !(1..=MAX_EDGE).contains(&self.output_width)
            || !between(self.brightness, 0.0, 2.0)
            || !between(self.contrast, 0.0, 2.0)
            || !between(self.saturation, 0.0, 2.0)
            || !between(self.sepia, 0.0, 1.0)
            || !between(self.vignette, 0.0, 1.0)
            || !between(self.volume, 0.0, 1.0)
            || !between(self.straighten, -45.0, 45.0)
            || !between(self.exposure, -2.0, 2.0)
            || !between(self.temperature, -1.0, 1.0)
            || !between(self.tint, -1.0, 1.0)
            || !between(self.shadows, -1.0, 1.0)
            || !between(self.highlights, -1.0, 1.0)
            || !between(self.gamma, 0.2, 3.0)
        {
            return Err("invalid-adjustment");
        }
        if !between(self.trim_start, 0.0, 86400.0)
            || !between(self.trim_end, 0.0, 86400.0)
            || (self.trim_end > 0.0 && self.trim_end <= self.trim_start)
        {
            return Err("invalid-trim");
        }
        if self.annotations.len() > 100 {
            return Err("too-many-annotations");
        }
        if self
            .annotations
            .iter()
            .map(|a| a.points.len())
            .sum::<usize>()
            > 2000
        {
            return Err("too-many-points");
        }
        for a in &self.annotations {
            if !["text", "rectangle", "ellipse", "line", "freehand"].contains(&a.kind.as_str())
                || a.text.chars().count() > 500
                || a.color.len() != 7
                || !a.color.starts_with('#')
                || !a.color[1..].bytes().all(|c| c.is_ascii_hexdigit())
                || !between(a.x, 0.0, 1.0)
                || !between(a.y, 0.0, 1.0)
                || !between(a.width, 0.001, 1.0)
                || !between(a.height, 0.001, 1.0)
                || !between(a.size, 0.001, 0.2)
                || !between(a.angle, -180.0, 180.0)
                || a.points.len() > 1024
                || (a.kind == "freehand" && a.points.len() < 2)
                || a.points.iter().flatten().any(|v| !between(*v, 0.0, 1.0))
            {
                return Err("invalid-annotation");
            }
        }
        if self.regions.len() > 20 {
            return Err("too-many-regions");
        }
        for region in &self.regions {
            let [x, y, w, h] = region.rect;
            if !["blur", "pixelate"].contains(&region.kind.as_str())
                || !between(x, 0.0, 1.0)
                || !between(y, 0.0, 1.0)
                || !between(w, 0.001, 1.0)
                || !between(h, 0.001, 1.0)
                || x + w > 1.000001
                || y + h > 1.000001
                || !between(region.strength, 0.005, 0.1)
            {
                return Err("invalid-region");
            }
        }
        Ok(())
    }

    pub fn dimensions(&self, width: u32, height: u32, limit: u32) -> (u32, u32) {
        let mut w = width as f64 * self.crop[2];
        let mut h = height as f64 * self.crop[3];
        if self.rotation == 90 || self.rotation == 270 {
            std::mem::swap(&mut w, &mut h);
        }
        let scale = (self.output_width as f64 / w)
            .min(limit as f64 / w.max(h))
            .min(1.0);
        (
            (w * scale).round().max(1.0) as u32,
            (h * scale).round().max(1.0) as u32,
        )
    }
}

#[wasm_bindgen]
pub struct EditorSession {
    history: Vec<Edit>,
    position: usize,
}

impl Default for EditorSession {
    fn default() -> Self {
        Self {
            history: vec![Edit::default()],
            position: 0,
        }
    }
}

#[wasm_bindgen]
impl EditorSession {
    #[wasm_bindgen(constructor)]
    pub fn new() -> Self {
        Self::default()
    }

    pub fn state(&self) -> String {
        serde_json::to_string(&self.history[self.position]).expect("validated edit serializes")
    }

    pub fn commit(&mut self, json: &str) -> String {
        if json.len() > 128_000 {
            return "project-too-large".into();
        }
        let edit: Edit = match serde_json::from_str(json) {
            Ok(edit) => edit,
            Err(_) => return "invalid-project".into(),
        };
        if let Err(code) = edit.validate() {
            return code.into();
        }
        if edit == self.history[self.position] {
            return String::new();
        }
        self.history.truncate(self.position + 1);
        self.history.push(edit);
        if self.history.len() > MAX_HISTORY {
            self.history.remove(0);
        }
        self.position = self.history.len() - 1;
        String::new()
    }

    pub fn undo(&mut self) {
        self.position = self.position.saturating_sub(1);
    }

    pub fn clear_history(&mut self) {
        let current = self.history[self.position].clone();
        self.history = vec![current];
        self.position = 0;
    }

    pub fn redo(&mut self) {
        self.position = (self.position + 1).min(self.history.len() - 1);
    }

    pub fn can_undo(&self) -> bool {
        self.position > 0
    }
    pub fn can_redo(&self) -> bool {
        self.position + 1 < self.history.len()
    }

    pub fn dimensions(&self, width: u32, height: u32, limit: u32) -> Vec<u32> {
        let (w, h) =
            self.history[self.position].dimensions(width, height, limit.clamp(1, MAX_EDGE));
        vec![w, h]
    }

    pub fn render(
        &self,
        rgba: &[u8],
        width: u32,
        height: u32,
        limit: u32,
    ) -> Result<Vec<u8>, JsValue> {
        render(&self.history[self.position], rgba, width, height, limit).map_err(JsValue::from_str)
    }
}

pub fn render(
    edit: &Edit,
    rgba: &[u8],
    width: u32,
    height: u32,
    limit: u32,
) -> Result<Vec<u8>, &'static str> {
    edit.validate()?;
    if width == 0
        || height == 0
        || width > MAX_EDGE
        || height > MAX_EDGE
        || rgba.len() != width as usize * height as usize * 4
    {
        return Err("invalid-frame");
    }
    let (ow, oh) = edit.dimensions(width, height, limit.clamp(1, MAX_EDGE));
    let mut output = vec![0; ow as usize * oh as usize * 4];
    let angle = edit.straighten.to_radians();
    let (sin, cos) = angle.sin_cos();
    let cover = (cos.abs() + sin.abs() * height as f64 / width as f64)
        .max(cos.abs() + sin.abs() * width as f64 / height as f64);
    let exposure = 2.0_f64.powf(edit.exposure);
    for y in 0..oh {
        for x in 0..ow {
            let mut u = (x as f64 + 0.5) / ow as f64;
            let mut v = (y as f64 + 0.5) / oh as f64;
            if edit.flip_x {
                u = 1.0 - u;
            }
            if edit.flip_y {
                v = 1.0 - v;
            }
            let (u, v) = match edit.rotation {
                90 => (v, 1.0 - u),
                180 => (1.0 - u, 1.0 - v),
                270 => (1.0 - v, u),
                _ => (u, v),
            };
            // Straighten the full source first, then crop/orient. One geometry serves preview and export.
            let tx = (edit.crop[0] + u * edit.crop[2] - 0.5) * width as f64;
            let ty = (edit.crop[1] + v * edit.crop[3] - 0.5) * height as f64;
            let sx = (width as f64 / 2.0 + (cos * tx + sin * ty) / cover - 0.5)
                .clamp(0.0, (width - 1) as f64);
            let sy = (height as f64 / 2.0 + (-sin * tx + cos * ty) / cover - 0.5)
                .clamp(0.0, (height - 1) as f64);
            let (x0, y0) = (sx.floor() as u32, sy.floor() as u32);
            let (fx, fy) = (sx.fract(), sy.fract());
            let mut p = [0.0; 4];
            for (px, py, weight) in [
                (x0, y0, (1.0 - fx) * (1.0 - fy)),
                ((x0 + 1).min(width - 1), y0, fx * (1.0 - fy)),
                (x0, (y0 + 1).min(height - 1), (1.0 - fx) * fy),
                ((x0 + 1).min(width - 1), (y0 + 1).min(height - 1), fx * fy),
            ] {
                let index = ((py * width + px) * 4) as usize;
                let alpha = rgba[index + 3] as f64 / 255.0;
                for c in 0..3 {
                    p[c] += rgba[index + c] as f64 * alpha * weight;
                }
                p[3] += alpha * weight;
            }
            if p[3] > 0.0 {
                for c in 0..3 {
                    p[c] /= p[3];
                }
            }
            let tone = (p[0] * 0.2126 + p[1] * 0.7152 + p[2] * 0.0722) / 255.0;
            let lift =
                64.0 * (edit.shadows * (1.0 - tone).powi(2) + edit.highlights * tone.powi(2));
            let white_balance = [
                edit.temperature * 32.0 + edit.tint * 16.0,
                -edit.tint * 32.0,
                -edit.temperature * 32.0 + edit.tint * 16.0,
            ];
            for c in 0..3 {
                let channel = ((p[c] * exposure + lift + white_balance[c]) / 255.0).clamp(0.0, 1.0);
                p[c] = if edit.gamma == 1.0 {
                    channel
                } else {
                    channel.powf(1.0 / edit.gamma)
                } * 255.0;
            }
            let luminance = p[0] * 0.2126 + p[1] * 0.7152 + p[2] * 0.0722;
            for channel in p.iter_mut().take(3) {
                *channel = ((luminance + (*channel - luminance) * edit.saturation)
                    * edit.brightness
                    - 127.5)
                    * edit.contrast
                    + 127.5;
            }
            let sepia = [
                p[0] * 0.393 + p[1] * 0.769 + p[2] * 0.189,
                p[0] * 0.349 + p[1] * 0.686 + p[2] * 0.168,
                p[0] * 0.272 + p[1] * 0.534 + p[2] * 0.131,
            ];
            let distance =
                ((x as f64 / ow as f64 - 0.5).powi(2) + (y as f64 / oh as f64 - 0.5).powi(2)) * 2.0;
            let out = ((y * ow + x) * 4) as usize;
            for c in 0..3 {
                output[out + c] = ((p[c] * (1.0 - edit.sepia) + sepia[c] * edit.sepia)
                    * (1.0 - edit.vignette * distance))
                    .round()
                    .clamp(0.0, 255.0) as u8;
            }
            output[out + 3] = (p[3] * 255.0).round() as u8;
        }
    }
    for region in &edit.regions {
        apply_region(&mut output, ow as usize, oh as usize, region);
    }
    Ok(output)
}

fn apply_region(output: &mut [u8], width: usize, height: usize, region: &Region) {
    let x0 = (region.rect[0] * width as f64).floor() as usize;
    let y0 = (region.rect[1] * height as f64).floor() as usize;
    let x1 = ((region.rect[0] + region.rect[2]) * width as f64)
        .ceil()
        .min(width as f64) as usize;
    let y1 = ((region.rect[1] + region.rect[3]) * height as f64)
        .ceil()
        .min(height as f64) as usize;
    let radius = (region.strength * width as f64).round().max(1.0) as usize;
    if region.kind == "pixelate" {
        for y in (y0..y1).step_by(radius) {
            for x in (x0..x1).step_by(radius) {
                let mut sum = [0u64; 4];
                let mut count = 0;
                for by in y..(y + radius).min(y1) {
                    for bx in x..(x + radius).min(x1) {
                        let i = (by * width + bx) * 4;
                        for c in 0..3 {
                            sum[c] += output[i + c] as u64 * output[i + 3] as u64;
                        }
                        sum[3] += output[i + 3] as u64;
                        count += 1;
                    }
                }
                let color = [
                    (sum[0] / sum[3].max(1)) as u8,
                    (sum[1] / sum[3].max(1)) as u8,
                    (sum[2] / sum[3].max(1)) as u8,
                    (sum[3] / count.max(1)) as u8,
                ];
                for by in y..(y + radius).min(y1) {
                    for bx in x..(x + radius).min(x1) {
                        output[(by * width + bx) * 4..(by * width + bx) * 4 + 4]
                            .copy_from_slice(&color);
                    }
                }
            }
        }
        return;
    }
    let (w, h) = (x1 - x0, y1 - y0);
    if w == 0 || h == 0 {
        return;
    }
    let mut pixels = vec![0u8; w * h * 4];
    for y in 0..h {
        for x in 0..w {
            let src = ((y0 + y) * width + x0 + x) * 4;
            let dst = (y * w + x) * 4;
            for c in 0..3 {
                pixels[dst + c] = (output[src + c] as u16 * output[src + 3] as u16 / 255) as u8;
            }
            pixels[dst + 3] = output[src + 3];
        }
    }
    let horizontal = box_pass(&pixels, w, h, radius, false);
    let blurred = box_pass(&horizontal, w, h, radius, true);
    for y in 0..h {
        for x in 0..w {
            let src = (y * w + x) * 4;
            let dst = ((y0 + y) * width + x0 + x) * 4;
            for c in 0..3 {
                output[dst + c] = (blurred[src + c] as u16 * 255 / (blurred[src + 3] as u16).max(1))
                    .min(255) as u8;
            }
            output[dst + 3] = blurred[src + 3];
        }
    }
}

fn box_pass(input: &[u8], w: usize, h: usize, radius: usize, vertical: bool) -> Vec<u8> {
    let mut result = vec![0; input.len()];
    let (lines, length) = if vertical { (w, h) } else { (h, w) };
    let mut prefix = vec![[0u64; 4]; length + 1];
    for line in 0..lines {
        for i in 0..length {
            let offset = if vertical {
                (i * w + line) * 4
            } else {
                (line * w + i) * 4
            };
            for c in 0..4 {
                prefix[i + 1][c] = prefix[i][c] + input[offset + c] as u64;
            }
        }
        for i in 0..length {
            let lo = i.saturating_sub(radius);
            let hi = (i + radius + 1).min(length);
            let offset = if vertical {
                (i * w + line) * 4
            } else {
                (line * w + i) * 4
            };
            for c in 0..4 {
                result[offset + c] = ((prefix[hi][c] - prefix[lo][c]) / (hi - lo) as u64) as u8;
            }
        }
    }
    result
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn older_projects_default_new_effects_without_changing_pixels() {
        let mut json = serde_json::to_value(Edit::default()).unwrap();
        for key in [
            "straighten",
            "exposure",
            "temperature",
            "tint",
            "shadows",
            "highlights",
            "gamma",
            "regions",
        ] {
            json.as_object_mut().unwrap().remove(key);
        }
        let restored: Edit = serde_json::from_value(json).unwrap();
        assert_eq!(restored, Edit::default());
        let pixels = [20, 90, 220, 255];
        assert_eq!(render(&restored, &pixels, 1, 1, 4096).unwrap(), pixels);
    }

    #[test]
    fn straighten_covers_corners_and_crop_matches_full_preview() {
        let pixels: Vec<u8> = (0..80 * 40)
            .flat_map(|i| [(i % 80 * 3) as u8, (i / 80 * 6) as u8, 50, 255])
            .collect();
        for angle in [-45.0, -12.5, 12.5, 45.0] {
            let edit = Edit {
                straighten: angle,
                ..Edit::default()
            };
            let full = render(&edit, &pixels, 80, 40, 4096).unwrap();
            assert!(full.chunks_exact(4).all(|p| p[3] == 255));
            let cropped = render(
                &Edit {
                    crop: [0.25, 0.25, 0.5, 0.5],
                    ..edit
                },
                &pixels,
                80,
                40,
                4096,
            )
            .unwrap();
            for y in 0..20 {
                assert_eq!(
                    &cropped[y * 40 * 4..(y + 1) * 40 * 4],
                    &full[((y + 10) * 80 + 20) * 4..((y + 10) * 80 + 60) * 4]
                );
            }
        }
    }

    #[test]
    fn retouch_only_changes_the_region_and_preserves_transparent_colors() {
        let mut pixels = vec![0; 40 * 20 * 4];
        for (i, p) in pixels.chunks_exact_mut(4).enumerate() {
            p.copy_from_slice(if i % 2 == 0 {
                &[255, 0, 0, 255]
            } else {
                &[0, 255, 0, 0]
            });
        }
        for kind in ["blur", "pixelate"] {
            let edit = Edit {
                regions: vec![Region {
                    kind: kind.into(),
                    rect: [0.25, 0.25, 0.5, 0.5],
                    strength: 0.1,
                }],
                ..Edit::default()
            };
            let original = render(&Edit::default(), &pixels, 40, 20, 4096).unwrap();
            let output = render(&edit, &pixels, 40, 20, 4096).unwrap();
            assert_ne!(output, original);
            for y in 0..20 {
                for x in 0..40 {
                    let i = (y * 40 + x) * 4;
                    if !(10..30).contains(&x) || !(5..15).contains(&y) {
                        assert_eq!(&output[i..i + 4], &original[i..i + 4]);
                    } else {
                        assert_eq!(output[i + 1], 0, "transparent green must not bleed");
                    }
                }
            }
        }
    }

    #[test]
    fn extra_adjustments_preserve_alpha_and_reject_out_of_range_values() {
        let edit = Edit {
            exposure: 1.0,
            ..Edit::default()
        };
        assert_eq!(
            render(&edit, &[40, 50, 60, 128], 1, 1, 4096).unwrap(),
            [80, 100, 120, 128]
        );
        assert!(
            Edit {
                gamma: 0.0,
                ..Edit::default()
            }
            .validate()
            .is_err()
        );
        assert!(
            Edit {
                straighten: 45.1,
                ..Edit::default()
            }
            .validate()
            .is_err()
        );
        assert!(
            Edit {
                regions: vec![Region {
                    kind: "blur".into(),
                    rect: [0.9, 0.0, 0.2, 0.5],
                    strength: 0.1
                }],
                ..Edit::default()
            }
            .validate()
            .is_err()
        );
    }

    #[test]
    fn rotates_pixels_and_dimensions_clockwise() {
        let edit = Edit {
            rotation: 90,
            ..Edit::default()
        };
        assert_eq!(edit.dimensions(2, 1, 4096), (1, 2));
        assert_eq!(
            render(&edit, &[255, 0, 0, 255, 0, 255, 0, 255], 2, 1, 4096).unwrap(),
            vec![255, 0, 0, 255, 0, 255, 0, 255]
        );
    }

    #[test]
    fn crop_and_flip_select_correct_source_pixels() {
        let edit = Edit {
            crop: [0.5, 0.0, 0.5, 1.0],
            ..Edit::default()
        };
        assert_eq!(
            render(&edit, &[255, 0, 0, 255, 0, 255, 0, 255], 2, 1, 4096).unwrap(),
            vec![0, 255, 0, 255]
        );
        let edit = Edit {
            flip_x: true,
            ..Edit::default()
        };
        assert_eq!(
            render(&edit, &[255, 0, 0, 255, 0, 255, 0, 255], 2, 1, 4096).unwrap(),
            vec![0, 255, 0, 255, 255, 0, 0, 255]
        );
    }

    #[test]
    fn invalid_edits_do_not_change_history_and_new_edits_clear_redo() {
        let mut session = EditorSession::new();
        let original = session.state();
        let mut edit = Edit {
            crop: [0.9, 0.0, 0.5, 1.0],
            ..Edit::default()
        };
        assert_eq!(
            session.commit(&serde_json::to_string(&edit).unwrap()),
            "invalid-crop"
        );
        assert_eq!(session.state(), original);
        edit.crop = [0.0, 0.0, 1.0, 1.0];
        edit.rotation = 90;
        assert!(
            session
                .commit(&serde_json::to_string(&edit).unwrap())
                .is_empty()
        );
        session.undo();
        assert!(session.can_redo());
        edit.rotation = 180;
        session.commit(&serde_json::to_string(&edit).unwrap());
        assert!(!session.can_redo());
    }

    #[test]
    fn rejects_bad_trim_version_and_frame_before_allocating() {
        assert_eq!(
            Edit {
                trim_start: 5.0,
                trim_end: 2.0,
                ..Edit::default()
            }
            .validate(),
            Err("invalid-trim")
        );
        assert_eq!(
            Edit {
                version: 2,
                ..Edit::default()
            }
            .validate(),
            Err("unsupported-version")
        );
        assert_eq!(
            render(&Edit::default(), &[], u32::MAX, 1, 4096),
            Err("invalid-frame")
        );
    }

    #[test]
    fn filters_preserve_alpha_and_grayscale_removes_chroma() {
        let edit = Edit {
            saturation: 0.0,
            ..Edit::default()
        };
        let pixels = render(&edit, &[255, 0, 0, 128], 1, 1, 4096).unwrap();
        assert_eq!(pixels, vec![54, 54, 54, 128]);
    }
}
