import os, math
from PIL import Image, ImageDraw, ImageFilter

def create_aislence_canvas(size):
    # Create RGBA image with 100% transparent background
    img = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    # Padding and geometry
    pad = max(1, int(round(size * 0.08)))
    box = [pad, pad, size - pad - 1, size - pad - 1]
    radius = max(2, int(round(size * 0.22)))

    # Outer subtle drop shadow for depth
    if size >= 32:
        shadow = Image.new('RGBA', (size, size), (0, 0, 0, 0))
        sdraw = ImageDraw.Draw(shadow)
        s_pad = pad
        sdraw.rounded_rectangle([s_pad, s_pad + max(1, int(size * 0.03)), size - s_pad - 1, size - s_pad - 1 + max(1, int(size * 0.03))], radius=radius, fill=(0, 0, 0, 60))
        shadow = shadow.filter(ImageFilter.GaussianBlur(radius=max(1, int(size * 0.04))))
        img.paste(shadow, (0, 0), shadow)

    # Frosted Glass Squircle Body (translucent acrylic/mica gradient)
    glass_body = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    gdraw = ImageDraw.Draw(glass_body)
    
    # Base fill: Translucent modern dark-glass (subtle silver/mica tint that pops on both dark & light taskbars)
    gdraw.rounded_rectangle(box, radius=radius, fill=(230, 235, 245, 175), outline=(255, 255, 255, 220), width=max(1, int(round(size * 0.04))))

    # Glass highlight gradient / inner sheen
    if size >= 32:
        sheen = Image.new('RGBA', (size, size), (0, 0, 0, 0))
        shdraw = ImageDraw.Draw(sheen)
        sheen_box = [pad + 1, pad + 1, size - pad - 2, pad + int((size - pad * 2) * 0.45)]
        shdraw.rounded_rectangle(sheen_box, radius=max(2, radius - 2), fill=(255, 255, 255, 90))
        sheen = sheen.filter(ImageFilter.GaussianBlur(radius=max(1, int(size * 0.03))))
        glass_body.alpha_composite(sheen)

    img.alpha_composite(glass_body)
    draw = ImageDraw.Draw(img)

    # The 3 macOS traffic light dots: Red, Yellow, Green
    # In small icons (16x16, 20x20, 24x24), buttons must be proportionately clear & recognizable
    if size <= 24:
        # Centered or prominent macOS dot trio
        dot_d = max(3, int(round(size * 0.22)))
        spacing = max(1, int(round(size * 0.07)))
        total_w = dot_d * 3 + spacing * 2
        start_x = (size - total_w) // 2
        cy = (size - dot_d) // 2

        # Red, Yellow, Green
        colors = [(255, 75, 70, 255), (255, 190, 40, 255), (45, 205, 70, 255)]
        for i, col in enumerate(colors):
            dx = start_x + i * (dot_d + spacing)
            draw.ellipse([dx, cy, dx + dot_d - 1, cy + dot_d - 1], fill=col, outline=(0, 0, 0, 80), width=1)
    else:
        # High resolution: authentically positioned at upper-left or centered with sleek Apple proportions
        dot_d = max(4, int(round(size * 0.16)))
        spacing = max(2, int(round(size * 0.08)))
        start_x = pad + max(3, int(round(size * 0.10)))
        cy = pad + max(3, int(round(size * 0.10)))

        colors = [
            ((255, 95, 86, 255), (220, 50, 45, 255)),
            ((255, 189, 46, 255), (225, 160, 25, 255)),
            ((39, 201, 63, 255), (25, 170, 45, 255))
        ]
        for i, (fill_col, outline_col) in enumerate(colors):
            dx = start_x + i * (dot_d + spacing)
            # Subtle glow
            glow = Image.new('RGBA', (size, size), (0, 0, 0, 0))
            gldraw = ImageDraw.Draw(glow)
            glow_pad = max(1, int(dot_d * 0.25))
            gldraw.ellipse([dx - glow_pad, cy - glow_pad, dx + dot_d + glow_pad, cy + dot_d + glow_pad], fill=(fill_col[0], fill_col[1], fill_col[2], 80))
            glow = glow.filter(ImageFilter.GaussianBlur(radius=max(1, int(size * 0.02))))
            img.alpha_composite(glow)

            # Dot body
            draw.ellipse([dx, cy, dx + dot_d, cy + dot_d], fill=fill_col, outline=outline_col, width=max(1, int(round(size * 0.015))))

    return img

sizes = [16, 20, 24, 32, 48, 64, 128, 256]
images = [create_aislence_canvas(s) for s in sizes]

base_dir = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
assets_dir = os.path.join(base_dir, 'assets')
os.makedirs(assets_dir, exist_ok=True)

ico_target = os.path.join(assets_dir, 'aislence.ico')
preview_target = os.path.join(assets_dir, 'aislence_preview.png')

# Save multi-resolution ICO
images[-1].save(
    ico_target,
    format='ICO',
    sizes=[(s, s) for s in sizes],
    append_images=images[:-1]
)
print("Saved multi-res ICO:", ico_target, "Size:", os.path.getsize(ico_target))

# Save 256x256 preview PNG
images[-1].save(preview_target, format='PNG')
print("Saved preview PNG:", preview_target)
