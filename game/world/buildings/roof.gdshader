shader_type canvas_item;
// Puts a layer of snow on everything that faces up.

uniform bool is_snowy = false;
uniform int depth = 5;

varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	vec4 color = texture(TEXTURE, UV);
	if (is_snowy && color.a > 0.5) {
		vec2 pixel = floor(UV / TEXTURE_PIXEL_SIZE);
		int layer = depth - int(mod(pixel.x * 7.0 + floor(pixel.x / 3.0) * 5.0, 3.0));
		for (int i = 1; i <= layer; i++) {
			vec2 above = UV - vec2(0.0, float(i) * TEXTURE_PIXEL_SIZE.y);
			if (above.y < REGION_RECT.y || texture(TEXTURE, above).a < 0.5) {
				// The outline stays, otherwise a white roof would vanish in front of white land.
				if (i > 1) color.rgb = i == layer ? vec3(0.76, 0.84, 0.91) : vec3(0.95, 0.97, 0.99);
				break;
			}
		}
	}
	COLOR = color * tint;
}
