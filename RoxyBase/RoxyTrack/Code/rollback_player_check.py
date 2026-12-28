"""rollback_player_check.py — headless-проверка ПОСЛЕ отката к MVP (data_version=stage2e_mvp).

Проверяет: открывается roxy_player.html?data=demo_showcase.json, 4 эпизода,
meta содержит data_version=stage2e_mvp, idle 12 с (эп.0, кадр 60), stage2e ck200k (эп.3, кадр 60),
скриншоты в Player/rollback_shots/.
"""
import os
from playwright.sync_api import sync_playwright

P = r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Player'
HTML = os.path.join(P, 'roxy_player.html')
OUT = os.path.join(P, 'rollback_shots')


def main():
    os.makedirs(OUT, exist_ok=True)
    url = 'file:///' + HTML.replace('\\', '/') + '?data=demo_showcase.json'
    with sync_playwright() as p:
        b = p.chromium.launch(channel='msedge', headless=True, args=['--allow-file-access-from-files'])
        pg = b.new_page(viewport={'width': 1400, 'height': 800}, device_scale_factor=1)
        errs = []
        pg.on('pageerror', lambda e: errs.append(str(e)[:300]))
        pg.goto(url); pg.wait_for_timeout(2500)
        print('pageerrors:', errs[:3])
        meta = pg.inner_text('#meta')
        print('meta:', meta)
        assert 'stage2e_mvp' in meta, 'data_version stage2e_mvp not in meta'
        opts = pg.eval_on_selector_all('#epi option', 'els => els.map(e => e.textContent)')
        print('episodes:', opts)
        assert len(opts) == 4, 'expected 4 episodes'
        pg.evaluate("document.getElementById('play').click()")  # pause
        for idx, name in ((0, 'idle'), (3, 'stage2e')):
            pg.select_option('#epi', str(idx)); pg.wait_for_timeout(500)
            pg.evaluate("(f)=>{const s=document.getElementById('seek'); s.value=f; s.dispatchEvent(new Event('input'));}", 60)
            pg.wait_for_timeout(300)
            hud = pg.inner_text('#hudPol').replace('\n', ' | ')
            print(name, 'HUD:', hud)
            pg.locator('main').screenshot(path=os.path.join(OUT, 'rollback_%s_f60.png' % name))
        pg.screenshot(path=os.path.join(OUT, 'rollback_full.png'))
        print('saved', OUT)
        b.close()


if __name__ == '__main__':
    main()
