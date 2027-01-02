shader_type canvas_item;
// Trees and plants: blends two seasons pixel by pixel and lets everything sway in the wind, the top more than the foot.

uniform sampler2D from_season : filter_nearest;
uniform sampler2D to_season : filter_nearest;
uniform float blend : hint_range(0.0, 1.0) = 1.0;
uniform float cell_height = 40.0;
uniform float cell_width = 32.0;
uniform float reach = 0.9; // In pixels, at the top
uniform float swaying_columns = 1000.0;

global uniform float world_time; // Stands still while the game is paused

varying vec2 world_position;

#include "res://game/world/terrain/noise.gdshaderinc"

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	vec2 pixel = floor(world_position);
	vec2 size = vec2(textureSize(to_season, 0));
	vec2 texel = UV * size;
	float column = floor(texel.x / cell_width);
	// Every row of pixels moves as a whole.
	float height = 1.0 - fract((floor(texel.y) + 0.5) / cell_height);
	// The whole tree moves as one, and neighbours almost at the same time: a light breeze that passes over the land.
	vec2 corner = world_position - (texel - floor(texel / vec2(cell_width, cell_height)) * vec2(cell_width, cell_height));
	vec2 place = floor(corner / 16.0 + 0.5);
	float breeze = sin(world_time * 0.9 - place.x * 0.11 - place.y * 0.05) * (0.75 + 0.25 * sin(world_time * 0.23 - place.x * 0.03));
	float sway = column >= swaying_columns ? 0.0 : reach * height * height * breeze;
	float x = clamp(texel.x + sway, column * cell_width + 0.5, (column + 1.0) * cell_width - 0.5);
	vec2 uv = vec2(x, texel.y) / size;
	COLOR = season_threshold(pixel) < blend ? texture(to_season, uv) : texture(from_season, uv);
}
