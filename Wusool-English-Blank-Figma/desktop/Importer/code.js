figma.showUI(__html__, {width:390,height:220});
const fontCache = new Map();
let rightEdge;
function number(value, fallback=0) {
  const result = Number(value);
  return value!==undefined && Number.isFinite(result) ? result : fallback;
}
function color(value) {
  if (!value || value==='none' || value==='transparent') return null;
  if (value.startsWith('#')) {
    const source=value.length===4?value.slice(1).replace(/./g,c=>c+c):value.slice(1);
    return {r:parseInt(source.slice(0,2),16)/255,g:parseInt(source.slice(2,4),16)/255,b:parseInt(source.slice(4,6),16)/255};
  }
  const channels=value.match(/[\d.]+/g);
  if (/^rgba?\(/.test(value) && channels?.length>=3) {
    return {r:Number(channels[0])/255,g:Number(channels[1])/255,b:Number(channels[2])/255};
  }
  return value==='white'?{r:1,g:1,b:1}:{r:0,g:0,b:0};
}
function paints(value) {
  const rgb = color(value);
  if (!rgb) return [];
  const matches = value.match(/[\d.]+/g);
  return [{type:'SOLID',color:rgb,opacity:value.startsWith('rgba')?number(matches[3],1):1}];
}
async function selectFont(attributes) {
  const family=(attributes['font-family']||'Inter').split(',')[0].trim();
  const weight=number(attributes['font-weight'],400);
  const italic=attributes['font-style']==='italic';
  const style=weight>=700?'Bold':weight>=600?'Semi Bold':weight>=500?'Medium':'Regular';
  const styles=italic?[style==='Regular'?'Italic':style+' Italic',style,'Regular']:[style,'Regular'];
  const key=family+'/'+style+'/'+italic;
  if (!fontCache.has(key)) {
    fontCache.set(key,(async()=>{
      for (const preferred of [...new Set([family,'Inter'])]) {
        for (const candidate of styles) {
          const font={family:preferred,style:candidate};
          try { await figma.loadFontAsync(font);return font; } catch {}
        }
      }
      const font={family:'Inter',style:'Regular'};
      await figma.loadFontAsync(font);
      return font;
    })());
  }
  return fontCache.get(key);
}
function place(node, frame, name, x, y) {
  frame.appendChild(node);
  node.name=name;
  node.x=x;
  node.y=y;
  return node;
}
function asSvg(source,page,x,y,w,h) {
  return figma.createNodeFromSvg(
    '<svg xmlns="http://www.w3.org/2000/svg" width="'+w+'" height="'+h+'" viewBox="'+[x,y,w,h].join(' ')+'"><defs>'+page.gradients+'</defs>'+source+'</svg>'
  );
}
async function renderLayer(layer,frame,page) {
  const {tag,attrs,name} = layer;
  const x=number(attrs.x), y=number(attrs.y);
  const w=Math.max(.01,number(attrs.width,1)), h=Math.max(.01,number(attrs.height,1));
  if (tag==='g') {
    const children=[];
    for (const child of layer.children) {
      const node=await renderLayer(child,frame,page);
      if(node) children.push(node);
    }
    if(!children.length)return null;
    const group=figma.group(children,frame);
    group.name=name;
    group.opacity=number(attrs.opacity,1);
    return group;
  }
  if (tag==='text') {
    if (!layer.value?.trim()) return null;
    const font=await selectFont(attrs);
    const node=figma.createText();
    node.fontName=font;
    node.fontSize=number(attrs['font-size'],16);
    node.characters=layer.value;
    node.fills=paints(attrs.fill);
    node.letterSpacing={unit:'PIXELS',value:number(attrs['letter-spacing'])};
    node.textAutoResize='WIDTH_AND_HEIGHT';
    const left=attrs['text-anchor']==='end'?x-node.width:x;
    return place(node,frame,layer.value,left,y-node.fontSize*.98);
  }
  if (tag==='image') {
    if (!layer.data?.startsWith('data:image/png;base64,')) return null;
    const data=figma.base64Decode(layer.data.split(',')[1]);
    const image=figma.createImage(data);
    const node=figma.createRectangle();
    node.resize(w,h);
    node.fills=[{type:'IMAGE',imageHash:image.hash,scaleMode:'FILL'}];
    return place(node,frame,name==='image'?'Image':name,x,y);
  }
  if (tag==='rect' && !layer.source) {
    const node=figma.createRectangle();
    node.resize(w,h);
    node.cornerRadius=number(attrs.rx);
    node.fills=paints(attrs.fill);
    node.strokes=paints(attrs.stroke);
    node.strokeWeight=number(attrs['stroke-width']);
    node.strokeAlign='CENTER';
    return place(node,frame,name==='rect'?'Shape':name,x,y);
  }
  if (tag==='rect'||tag==='svg') {
    const node=asSvg(layer.source,page,x,y,w,h);
    return place(node,frame,name,x,y);
  }
  if (tag==='path') {
    const image=asSvg(layer.source,page,0,0,page.width,page.height);
    image.clipsContent=false;
    return place(image,frame,name,0,0);
  }
  return null;
}
figma.ui.onmessage=async ({type,page})=>{
  if(type!=='import')return;
  let frame;
  try {
    frame=figma.createFrame();
    frame.name=page.filename+' (English)';
    frame.resize(page.width,page.height);
    if (rightEdge===undefined) rightEdge=figma.currentPage.children.reduce((max,node)=>node===frame?max:Math.max(max,node.x+node.width+64),0);
    frame.x=rightEdge;
    frame.y=0;
    frame.clipsContent=true;
    for (const layer of page.layers) await renderLayer(layer,frame,page);
    rightEdge+=frame.width+64;
    figma.currentPage.selection=[frame];
    figma.viewport.scrollAndZoomIntoView([frame]);
    figma.ui.postMessage({type:'complete'});
  } catch(error) {
    if(frame)frame.remove();
    figma.ui.postMessage({type:'error',error:String(error.message||error)});
  }
};
