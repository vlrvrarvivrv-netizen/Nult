from playwright.sync_api import sync_playwright
import pathlib
with sync_playwright() as p:
 b=p.chromium.launch(args=['--no-sandbox'])
 t=b.new_page(viewport={'width':1280,'height':760});t.on('pageerror',lambda e:print('error',e))
 t.add_init_script('''window.chrome=window.chrome||{};window.chrome.webview={postMessage(m){window.last=m},addEventListener(k,f){window.receive=(type,data)=>f({data:{type,data}})}}''')
 t.goto(pathlib.Path('bin/ui.html').resolve().as_uri())
 t.evaluate("receive('mode',{ready:true,busy:false,text:'Локально'})")
 t.screenshot(path='preview.png')
 for w,h in [(800,510),(1920,940),(1100,700)]:
  t.set_viewport_size({'width':w,'height':h})
  print(t.evaluate("[document.body.scrollWidth,document.body.scrollHeight,document.querySelector('.links').getBoundingClientRect().bottom]"))
 t.click('#glow');t.click('#fold');t.click('#fold');t.click('.links button');t.press('#q','Enter');assert t.evaluate('last.op')=='ask'
 t.evaluate("receive('mode',{ready:true,busy:true,text:'...'});receive('token','Привет')");t.click('#send');assert t.evaluate('last.op')=='stop'
 t.evaluate("receive('error','Остановлено');receive('mode',{ready:true,busy:false,text:'Локально'})")
 t.fill('#q','Вопрос');t.press('#q','Enter');t.evaluate("receive('done','Я Nult.');receive('mode',{ready:true,busy:false,text:'Локально'})");assert t.evaluate('last.op')=='save'
 t.click('#fresh');t.click('#recent button');assert t.locator('.bot').last.inner_text()=='Я Nult.'
 print('ok')
