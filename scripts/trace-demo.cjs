const {createRequire}=require('node:module');
const {resolve}=require('node:path');
const {writeFileSync,mkdirSync}=require('node:fs');
const {randomUUID,randomBytes}=require('node:crypto');
const req=createRequire(resolve(__dirname,'../web/package.json'));
const {HubConnectionBuilder,HttpTransportType,LogLevel}=req('@microsoft/signalr');
const base=process.env.PULSEFORMS_BASE_URL||'http://localhost:8080';
async function call(path,body,cookie,extra={}) {
  const response=await fetch(base+path,{method:body===undefined?'GET':'POST',headers:{Origin:base,'Content-Type':'application/json',...(cookie?{Cookie:cookie}:{}),...extra},body:body===undefined?undefined:JSON.stringify(body)});
  if(!response.ok) throw new Error(path+': HTTP '+response.status);
  return {body:response.status===204?null:await response.json(),response};
}
async function account() {
  const r=await call('/api/auth/register',{login:'demo-'+randomUUID().replaceAll('-','').slice(0,14),password:randomBytes(18).toString('base64url')});
  return r.response.headers.get('set-cookie').split(';')[0];
}
(async()=>{
  const owner=await account(),voter=await account();
  const {body:survey}=await call('/api/surveys/',{title:'Проверка сквозной трассировки',description:'API → Worker → DB → SignalR → receipt',questions:[{id:'q',title:'HTTP чтение',kind:'SingleChoice',required:true,choices:[{id:'a',text:'GET'},{id:'b',text:'POST'}],correctChoiceIds:['a']}],requireLogin:true,isQuiz:true,reportMinutes:0},owner);
  await call(`/api/surveys/${survey.id}/status`,{status:'Published',version:survey.version},owner);
  const hub=new HubConnectionBuilder().withUrl(base+'/realtime/hub',{transport:HttpTransportType.WebSockets,skipNegotiation:true,headers:{Cookie:owner,Origin:base}}).configureLogging(LogLevel.None).build();
  const correlationId='defense-'+randomUUID();
  let resolveNotice; const notice=new Promise(resolve=>resolveNotice=resolve);
  hub.on('notification',n=>{if(n.surveyId===survey.id&&n.kind==='vote')resolveNotice(n)});
  try {
    await hub.start();
    const traceId=randomBytes(16).toString('hex');
    const traceparent=`00-${traceId}-${randomBytes(8).toString('hex')}-01`;
    const vote=await call(`/api/public/${survey.id}/responses`,{answers:[{questionId:'q',choiceIds:['a'],text:null,fileId:null}]},voter,{'X-Correlation-ID':correlationId,traceparent});
    let timer; const n=await Promise.race([notice,new Promise((_,reject)=>{timer=setTimeout(()=>reject(new Error('SignalR timeout')),30000)})]); clearTimeout(timer);
    const receipt=await call(`/realtime/inbox/${n.id}/received`,{},owner,{'X-Correlation-ID':n.correlationId,traceparent:n.traceParent});
    const evidence={checkedAt:new Date().toISOString(),surveyId:survey.id,notificationId:n.id,correlationId,apiTraceId:vote.response.headers.get('X-Trace-ID'),notificationTraceId:n.traceParent?.split('-')[1],receiptTraceId:receipt.response.headers.get('X-Trace-ID'),websocket:'pass',receiptStatus:receipt.response.status};
    if(n.correlationId!==correlationId||evidence.apiTraceId!==traceId||evidence.notificationTraceId!==traceId||evidence.receiptTraceId!==traceId) throw new Error('Trace propagation mismatch: '+JSON.stringify(evidence));
    mkdirSync(resolve(__dirname,'../artifacts'),{recursive:true}); writeFileSync(resolve(__dirname,'../artifacts/trace-demo.json'),JSON.stringify(evidence,null,2)); console.log(JSON.stringify(evidence,null,2));
  } finally {await hub.stop()}
})().catch(error=>{console.error(error.message);process.exitCode=1});
