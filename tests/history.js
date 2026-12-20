// Run the shipped inline script with a minimal WebView2 bridge, without a browser.
const fs=require('node:fs'), vm=require('node:vm'), assert=require('node:assert/strict')
const script=fs.readFileSync('bin/ui.html','utf8').split('<script>')[1].split('</script>')[0]
function session(){
 const elements={},sent=[]
 const node=()=>({classList:{toggle(){},add(){},remove(){}},append(){},replaceChildren(){},removeAttribute(){},focus(){},style:{},value:'',selectedIndex:0})
 const find=k=>elements[k]??=node()
 let receive
 const context={window:{chrome:{webview:{postMessage:m=>sent.push(m),addEventListener:(k,f)=>receive=(type,data)=>f({data:{type,data}})}}},
 document:{querySelector:find,querySelectorAll:()=>[],createElement:node,createTextNode:t=>t,body:node()}}
 vm.runInNewContext(script,context)
 return {receive,sent,find}
}
const pair=[{role:'user',content:'А'},{role:'assistant',content:'Б'}]
let failures=0
for(const [type,value,valid] of [['history','{',false],['history','[[]]',false],['history','[[null]]',false],['history',JSON.stringify([pair]),true],['legacy',JSON.stringify(pair),true],['history','[]',true]]){
 const {receive,sent,find}=session()
 try{
  receive(type,value)
  receive('mode',{busy:false,ready:true,text:'OK'})
  find('#q').value='Вопрос'
  find('#send').onclick()
  assert.equal(sent.at(-1).op==='ask',valid)
  if(valid){
   receive('done','ответ')
   const chats=JSON.parse(sent.at(-1).text)
   assert.equal(chats.length,value==='[]'?1:2)
   if(chats.length===2)assert.deepEqual(chats[1],pair)
  }
 }catch(e){failures++;console.error(type,value,e.message)}
}
console.log('history:',6-failures,'/ 6')
process.exitCode=failures?1:0

{
 const {receive,find,sent}=session()
 const profiles=JSON.parse(fs.readFileSync('bin/profiles.json','utf8'))
 receive('profiles',profiles)
 receive('hardware',{ram:16000,vram:8192})
 find('#autoPick').onclick()
 assert.equal(find('#quant').value,'Coder-7B')
 assert.equal(find('#ctx').value,'8192')
 find('#projector').checked=true
 find('#autoPick').onclick()
 assert.equal(find('#quant').value,'Q6_K')
 assert.equal(find('#ctx').value,'16384')
 receive('hardware',{ram:0,vram:0})
 find('#autoPick').onclick()
 assert.equal(find('#quant').value,'Q4_K_M')
 assert.equal(find('#ctx').value,'8192')
 receive('mode',{ready:true,busy:false,text:'OK'})
 for(const [i,key] of ['code','logic','dialog'].entries()){
  find('#profile').selectedIndex=i
  find('#profile').onchange()
  find('#q').value='тест'
  find('#send').onclick()
  const settings=sent.at(-2)
  assert.equal(settings.profile,key)
  assert.equal(Number(settings.text),profiles[key].temperature)
  assert.equal(Number(settings.history),profiles[key].top_p)
  assert.equal(Number(settings.k),profiles[key].top_k)
  assert.equal(sent.at(-1).text,'тест')
  receive('done','**тест**\n|а|б|\n|---|---|\n|1|2|\n```cpp\nint x;\n```')
  receive('mode',{ready:true,busy:false,text:'OK'})
 }
 find('#preset').selectedIndex=1
 find('#preset').onchange()
 assert.equal(Number(find('#temp').value),.2)
 find('#preset').selectedIndex=2
 find('#preset').onchange()
 assert.equal(Number(find('#temp').value),.9)
 console.log('profiles, presets, memory: OK')
}
