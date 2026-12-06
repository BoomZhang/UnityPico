"""Generate small seamless-ish PBR micro textures for the cockpit (no deps beyond numpy/Pillow)."""
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/SolarWanderer/Textures/Cockpit"
OUT.mkdir(parents=True, exist_ok=True)
SIZE = 512
rng = np.random.default_rng(7319)


def normal_from_height(height, strength=2.0):
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * strength
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * strength
    nz = np.ones_like(height)
    length = np.sqrt(dx * dx + dy * dy + nz * nz)
    n = np.stack((-dx / length, -dy / length, nz / length), axis=-1)
    return np.uint8(np.clip(n * 0.5 + 0.5, 0, 1) * 255)


def save_normal(name, height, strength):
    Image.fromarray(normal_from_height(height, strength), "RGB").save(OUT / name)


y, x = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
noise = rng.random((SIZE, SIZE), dtype=np.float32)

# Fine brushed metal: long directional strands plus very broad machining variation.
strands = rng.random((1, SIZE), dtype=np.float32)
brushed = (np.repeat(strands, SIZE, axis=0) - 0.5) * 0.22
brushed += (noise - 0.5) * 0.055
brushed += np.sin(y * 0.42 + np.sin(x * 0.015) * 2.0) * 0.012
save_normal("CockpitMetal_Normal.png", brushed, 3.2)

# Metallic R + smoothness A. G/B are reserved for future AO detail.
metallic = np.full((SIZE, SIZE), 218, np.uint8)
smooth = np.clip(145 + (noise - 0.5) * 24 + strands * 12, 110, 175).astype(np.uint8)
mask = np.zeros((SIZE, SIZE, 4), np.uint8)
mask[..., 0] = metallic
mask[..., 1] = 128
mask[..., 2] = 0
mask[..., 3] = smooth
Image.fromarray(mask, "RGBA").save(OUT / "CockpitMetal_MetallicSmoothness.png")

# Woven upholstery: crossed threads at two frequencies and subtle fibre noise.
warp = np.sin(x * (2 * np.pi / 7.0)) * 0.5 + 0.5
weft = np.sin(y * (2 * np.pi / 6.0)) * 0.5 + 0.5
weave = (warp * 0.55 + weft * 0.45 - 0.5) * 0.32 + (noise - 0.5) * 0.08
save_normal("CockpitFabric_Normal.png", weave, 4.5)

# Satin composite panels: much subtler orange-peel than fabric.
panel = (noise - 0.5) * 0.07 + np.sin((x + y) * 0.11) * 0.008
save_normal("CockpitPanel_Normal.png", panel, 1.5)

print("Generated cockpit micro textures in", OUT)
