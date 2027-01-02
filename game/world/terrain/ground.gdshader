shader_type canvas_item;
// Draws the whole ground from one texel per tile. The borders between two kinds of ground are ragged instead of straight,
// water moves, and trodden paths appear where the map of trails says so. All patterns lie on whole world pixels.

uniform sampler2D tiles : filter_nearest; // Row in the season textures, one texel per tile
uniform sampler2D trails : filter_linear; // How trodden the ground is
uniform sampler2D from_season : filter_nearest;
uniform sampler2D to_season : filter_nearest;
uniform float blend : hint_range(0.0, 1.0) = 1.0;
uniform vec2 map_size = vec2(512.0);
uniform int terrain_count = 8;
uniform int variants = 8;

const float TILE = 16.0;
const int WATER = 1; // Deep and shallow water come first.
const int SAND = 2;
const int GRASS = 3;
const int FOREST = 4;
const int PATH = 5;
const int FIELD = 6; // Keeps straight borders.

global uniform float world_time; // Stands still while the game is paused

varying vec2 world_position;

#include "res://game/world/terrain/noise.gdshaderinc"

int row_of(vec2 tile) {
	return int(texelFetch(tiles, ivec2(clamp(tile, vec2(0.0), map_size - 1.0)), 0).r * 255.0 + 0.5);
}

// The row whose ground is visible at this pixel, which may reach over from a neighbouring tile.
int ground_at(vec2 pixel) {
	int own = row_of(floor(pixel / TILE));
	if (own % terrain_count == FIELD) return own;
	vec2 shift = vec2(smooth_noise(pixel / 7.0), smooth_noise(pixel / 7.0 + 57.0)) - 0.5;
	shift = shift * 13.0 + (vec2(hash(pixel), hash(pixel + 11.0)) - 0.5) * 1.5;
	int other = row_of(floor((pixel + shift) / TILE));
	return other % terrain_count == FIELD ? own : other;
}

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	vec2 pixel = floor(world_position);
	int row = ground_at(pixel);
	int terrain = row % terrain_count;

	bool is_trail = false;
	if (terrain == GRASS || terrain == FOREST || terrain == SAND) {
		float worn = texture(trails, (pixel + 0.5 + 6.0 * (smooth_noise(pixel / 6.0) - 0.5)) / (map_size * TILE)).r;
		is_trail = worn > 0.42 + 0.3 * hash(pixel) * (1.0 - worn);
		if (is_trail) row += PATH - terrain;
	}

	vec2 tile = floor(pixel / TILE);
	float variant = floor(hash(tile + 3.0) * float(variants));
	vec2 uv = (vec2(variant, float(row)) * TILE + mod(pixel, TILE) + 0.5) / vec2(textureSize(to_season, 0));
	float threshold = season_threshold(pixel);
	vec3 color = threshold < blend ? texture(to_season, uv).rgb : texture(from_season, uv).rgb;

	// Wide, soft patches, so that large meadows do not look the same everywhere.
	float patch_tone = smooth_noise(pixel / 110.0) + 0.5 * smooth_noise(pixel / 37.0) + 0.12 * hash(pixel);
	color *= 0.94 + 0.04 * floor(patch_tone * 3.0);

	if (terrain <= WATER) {
		int above = ground_at(pixel - vec2(0.0, 3.0)) % terrain_count;
		int near = ground_at(pixel - vec2(0.0, 1.0)) % terrain_count;
		float wave = sin(world_time * 1.1 + 6.0 * smooth_noise(pixel / 24.0));
		bool is_shore = above > WATER
			|| ground_at(pixel + vec2(2.0, 0.0)) % terrain_count > WATER
			|| ground_at(pixel - vec2(2.0, 0.0)) % terrain_count > WATER
			|| ground_at(pixel + vec2(0.0, 2.0)) % terrain_count > WATER;
		if (near > WATER) color *= 0.72;
		else if (is_shore && hash(pixel + floor(world_time * 1.5)) < 0.55 + 0.35 * wave) color = mix(color, vec3(0.9, 0.96, 1.0), 0.6);
		else {
			// Short glints that drift and blink.
			vec2 cell = floor((pixel + vec2(world_time * 3.0, 0.0)) / vec2(7.0, 3.0));
			float blink = sin(world_time * 0.9 + 40.0 * hash(cell));
			if (hash(cell + 5.0) > 0.86 && blink > 0.55 && mod(pixel.y, 3.0) < 1.0) color = mix(color, vec3(0.85, 0.94, 1.0), 0.45);
			else if (sin(pixel.y * 0.7 + 7.0 * smooth_noise(pixel / vec2(22.0, 9.0) + world_time * 0.12)) > 0.9) color *= 1.07;
		}
	} else if (!is_trail && (terrain == SAND || terrain == PATH)) {
		// Grass stands a little higher and throws a thin shadow.
		int above = ground_at(pixel - vec2(0.0, 1.0)) % terrain_count;
		if (above == GRASS || above == FOREST) color *= 0.82;
	}
	COLOR = vec4(color, 1.0);
}
