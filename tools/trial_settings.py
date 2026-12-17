"""Shared scoring request. Only native rehearsal can establish actual settings."""


def requested_settings():
    """Edition 1 uses one common profile, with no per-engine quality overrides."""
    return {
        "version": 1,
        "status": "proposed",
        "seed": 1701,
        "candidates": [
            {"engine": "Godot 4.8", "renderer": "Forward+"},
            {"engine": "Unity 6", "renderer": "URP Forward"},
        ],
        "host": {
            "model": "MacBook Air M1", "unified_memory_gb": 16, "internal_display_hz": 60,
            "input": ["keyboard", "external_mouse"], "build": "offline_arm64_release",
        },
        "rendering": {
            "driver": "Metal", "scene_px": [1600, 1000], "output_and_ui_px": [2560, 1600],
            "cap_fps": 60, "dynamic_resolution": False, "automatic_quality": False,
            "generated_frames": False,
        },
        "presentation": {
            "scaling_filter": "bilinear", "scene_msaa_samples": 2,
            "vsync_interval": 1, "ui_after_upscale": True,
        },
        "simulation": {
            "physics_hz": 60, "input": "input_and_camera_replay", "movement": "normal_physics",
            "weather": "simulation_and_weather", "first_run_recorded_separately": True,
            "warmup_laps": 0, "clear_caches_between_laps": False,
        },
        "camera": {
            "view": "first_person", "vertical_fov_deg": 65, "near_m": 0.05, "far_m": 1500,
            "shake": False, "head_bob": False, "input_smoothing": False,
        },
        "workload": {
            "directional_lights": 1, "shadow_distance_m": 80, "shadow_cascades": 2,
            "directional_shadow_atlas_px": [2048, 2048], "home_interior_lights": 1,
            "material_anisotropy": 4, "material_mipmaps": True, "biome_filter": "nearest",
            "fog": "distance", "ocean": "animated", "reflections": "sky_cubemap",
            "storm_rain": True, "spatial_audio": True,
        },
        "postprocessing": {
            "exposure_multiplier": 1, "auto_exposure": False, "motion_blur": False,
            "chromatic_aberration": False, "film_grain": False, "depth_of_field": False,
        },
        "native_evidence_required_per_candidate": [
            "host_os_display_input_and_power_state",
            "revision_and_executable_sha256",
            "editor_patch_export_tools_packages_backend_and_build_flags",
            "native_arm64_offline_release_without_profiler",
            "actual_renderer_and_driver_without_fallback",
            "actual_scene_ui_and_output_pixels",
            "actual_scaling_msaa_vsync_and_frame_cap",
            "effective_camera_postprocessing_and_physics_step",
            "asset_and_exported_placement_path_digests",
            "mesh_collision_lod_texture_and_compression_settings",
            "lighting_water_weather_effects_and_audio_settings",
            "cache_state_and_first_launch_costs",
            "replay_transforms_active_counts_streaming_and_completed_work",
            "placeholders_visible_differences_and_unmatched_controls",
        ],
    }


def _require(actual, expected, path):
    """Compare JSON values strictly, including boolean vs integer switches."""
    if type(actual) is type(expected):
        if isinstance(expected, dict) and actual.keys() == expected.keys():
            for key, value in expected.items():
                _require(actual[key], value, f"{path}.{key}")
            return
        if isinstance(expected, list) and len(actual) == len(expected):
            for index, value in enumerate(expected):
                _require(actual[index], value, f"{path}[{index}]")
            return
        if not isinstance(expected, (dict, list)) and actual == expected:
            return
    raise ValueError(f"{path} differs from the proposed matched settings")


def validate_settings(settings, plan):
    """Require both the fixed edition and agreement with the island manifest."""
    _require(settings, requested_settings(), "matched_settings")
    if not isinstance(plan, dict) or not isinstance(plan.get("bindings"), dict):
        raise ValueError("Expected an island plan with bindings")
    _require(plan.get("protocol_edition"), settings["version"], "plan.protocol_edition")
    _require(plan["bindings"].get("seed"), settings["seed"], "plan.bindings.seed")
    for key in ("status", "candidates", "host", "rendering"):
        _require(plan.get(key), settings[key], f"plan.{key}")
