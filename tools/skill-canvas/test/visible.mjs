function seen(el){
  if(!el?.checkVisibility({opacityProperty: true, visibilityProperty: true, contentVisibilityAuto: true})) return false;
  let {left, top, right, bottom} = el.getBoundingClientRect();
  for(let a = el; a; a = a.parentElement){
    const c = getComputedStyle(a);
    if(c.clipPath !== 'none' || c.clip !== 'auto') return false;
    if(a === el || a === document.body || a === document.documentElement) continue;
    const r = a.getBoundingClientRect(), cuts = v => v === 'hidden' || v === 'clip';
    if(cuts(c.overflowX)){ left = Math.max(left, r.left); right = Math.min(right, r.right); }
    if(cuts(c.overflowY)){ top = Math.max(top, r.top); bottom = Math.min(bottom, r.bottom); }
  }
  const w = right - left, h = bottom - top;
  if(!(el instanceof SVGGeometryElement || el instanceof SVGTextContentElement)) return w > 0 && h > 0;
  const c = getComputedStyle(el), paints = (p, o) => p !== 'none' && !/^rgba\(.*,\s*0\)$/.test(p) && +o > 0;
  const stroked = paints(c.stroke, c.strokeOpacity) && parseFloat(c.strokeWidth) > 0;
  return (paints(c.fill, c.fillOpacity) && w > 0 && h > 0) || (stroked && w >= 0 && h >= 0 && w + h > 0);
}

export const installSeen = page => page.send('Page.addScriptToEvaluateOnNewDocument', {source: `globalThis.__seen = ${seen};`});
