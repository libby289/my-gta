"""East pool enamel atlas. Pixel coordinates start at the top left."""
CHIPS = dict(
    teal='275656', trim='48817B', steel='A9B5B4', shadow='233539',
    silver='D4DAD7', cobalt='235179', blue='3A7496', stone='A69F93',
    ivory='DFDBCB', chalk='EAE9E0', lip='D3CFBC', fascia='B8B3A6',
    grout='777F7B', joint='465857', tile='85A9A7', edge='4D8382',
    ring='D95A28', tape='F0E9D2', rope='DBB065', brass='C19650',
    cover='728785', black='1E3034', cream='CEC3AE', wear='8C938A',
)

SIGNS = {
    'title': (12, 396, 1012, 560),
    'closed': (12, 588, 610, 800),
    'warning': (638, 588, 1012, 800),
    'grate': (12, 832, 1012, 1012),
}

def region(chip):
    if chip in SIGNS:
        return SIGNS[chip]
    i = list(CHIPS).index(chip)
    u, v = (i % 8) * 128, (i // 8) * 128
    return u+14, v+14, u+114, v+114
