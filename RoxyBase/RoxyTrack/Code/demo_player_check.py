"""demo_player_check.py — проверка демо-плеера (demo_showcase.json) в headless Edge: открыть, 2 эпизода, HUD, скриншоты."""
import os, sys
from playwright.sync_api import sync_playwright

P = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Player'
HTML = os.path.join(P, 'roxy_player.html')
OUT = os.path.join(P, 'demo_shots')


def main():
    os.makedirs(OUT, exist_ok=True)
    url = 'file:///' + HTML.replace('\\', '/') + '?data=demo_showcase.json'
    with sync_playwright() as p:
        b = p.chromium.launch(channel='msedge', headless=True, args=['--allow-file-access-from-files'])
        pg = b.new_page(viewport={'width': 1400, 'height': 800}, device_scale_factor=1)
        errs = []
        pg.on('pageerror', lambda e: errs.append(str(e)[:300]))
        pg.goto(url); pg.wait_for_timeout(2000)
        print('pageerrors:', errs[:3])
        print('meta:', pg.inner_text('#meta'))
        opts = pg.eval_on_selector_all('#epi option', 'els => els.map(e => e.textContent)')
        print('episodes:', opts)
        print('select options count:', len(opts))
        pg.evaluate("document.getElementById('play').click()")  # pause
        # episode 0: idle frame 60
        pg.evaluate("(f)=>{const s=document.getElementById('seek'); s.value=f; s.dispatchEvent(new Event('input'));}", 60)
        pg.wait_for_timeout(300)
        print('idle frame60 HUD:', pg.inner_text('#hudPol').replace('\n', ' | '))
        pg.locator('main').screenshot(path=os.path.join(OUT, 'demo_idle_f60.png'))
        # episode 1: walk frame 60
        pg.select_option('#epi', '1'); pg.wait_for_timeout(400)
        pg.evaluate("(f)=>{const s=document.getElementById('seek'); s.value=f; s.dispatchEvent(new Event('input'));}", 60)
        pg.wait_for_timeout(300)
        print('walk frame60 HUD:', pg.inner_text('#hudPol').replace('\n', ' | '))
        pg.locator('main').screenshot(path=os.path.join(OUT, 'demo_walk_f60.png'))
        print('saved', OUT)
        b.close()


if __name__ == '__main__':
    main()
