(function(root){
  'use strict';
  // Only change the outer region connected to the most common opaque edge color.
  function adjust(data,width,height,opacity,tolerance){
    if(!Number.isInteger(width)||!Number.isInteger(height)||width<1||height<1||data.length!==width*height*4)throw new Error('Invalid image dimensions');
    const out=new Uint8ClampedArray(data),amount=Math.max(0,Math.min(100,Number(opacity)||0))/100;
    if(amount===1)return out;
    const border=[],bins=new Map();
    for(let x=0;x<width;x++){border.push(x);if(height>1)border.push((height-1)*width+x);}
    for(let y=1;y<height-1;y++){border.push(y*width);if(width>1)border.push(y*width+width-1);}
    let best=null;
    for(const pixel of border){const i=pixel*4;if(data[i+3]<128)continue;
      const key=(data[i]>>4)*256+(data[i+1]>>4)*16+(data[i+2]>>4);
      let bin=bins.get(key);if(!bin){bin={count:0,index:i};bins.set(key,bin);}bin.count++;
      if(!best||bin.count>best.count)best=bin;
    }
    if(!best)return out;
    const at=best.index,limit=Math.max(0,Math.min(100,Number(tolerance)||0))*2.55;
    const seen=new Uint8Array(width*height),queue=new Int32Array(width*height);let read=0,write=0;
    function visit(pixel){if(seen[pixel])return;seen[pixel]=1;const i=pixel*4;
      if(data[i+3]===0||Math.max(Math.abs(data[i]-data[at]),Math.abs(data[i+1]-data[at+1]),Math.abs(data[i+2]-data[at+2]))<=limit)queue[write++]=pixel;
    }
    for(const pixel of border)visit(pixel);
    while(read<write){const pixel=queue[read++],i=pixel*4;out[i+3]=Math.round(data[i+3]*amount);
      const x=pixel%width,y=Math.floor(pixel/width);if(x)visit(pixel-1);if(x+1<width)visit(pixel+1);if(y)visit(pixel-width);if(y+1<height)visit(pixel+width);
    }
    return out;
  }
  function fill(data,color,opacity){
    if(data.length%4||!/^#[0-9a-f]{6}$/i.test(color))throw new Error('Invalid background');
    const out=new Uint8ClampedArray(data),a=Math.max(0,Math.min(100,Number(opacity)||0))/100;
    if(a===0)return out;
    const rgb=[1,3,5].map(i=>parseInt(color.slice(i,i+2),16));
    for(let i=0;i<data.length;i+=4){const front=data[i+3]/255,back=a*(1-front),total=front+back;
      for(let c=0;c<3;c++)out[i+c]=Math.round((data[i+c]*front+rgb[c]*back)/total);
      out[i+3]=Math.round(total*255);
    }
    return out;
  }
  const api={adjust,fill};if(typeof module==='object'&&module.exports)module.exports=api;else root.DeviceDeskImageBackground=api;
})(typeof globalThis!=='undefined'?globalThis:this);
