from playwright.sync_api import sync_playwright
import os
P=r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Player'
with sync_playwright() as p:
    b=p.chromium.launch(channel='msedge',headless=True,args=['--allow-file-access-from-files'])
    pg=b.new_page(viewport={'width':1400,'height':1000},device_scale_factor=1)
    errs=[]; pg.on('pageerror',lambda e:errs.append(str(e)[:200]))
    pg.goto('file:///'+os.path.join(P,'demo_investor.html').replace('\\','/')); pg.wait_for_timeout(2500)
    print('errors',errs[:2]); print(pg.title())
    imgs=pg.eval_on_selector_all('img','els=>els.map(e=>[e.naturalWidth,e.naturalHeight])'); print('imgs',imgs)
    pg.screenshot(path=os.path.join(P,'demo_shots','demo_investor_page.png'),full_page=True)
    print('saved screenshot')
    b.close()
