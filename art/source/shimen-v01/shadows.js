// Project the meshes onto the ground plane, never the upright sprite. Short,
// rightward shadows follow the game's contact shadows even under the bridge.
window.shimenShadow = (root, spec) => {
  const mask = document.createElement("canvas");
  mask.width = mask.height = 640;
  const ctx = mask.getContext("2d");
  const out = document.createElement("canvas");
  out.width = out.height = 320;
  const target = out.getContext("2d");
  const scale = 448 / (spec.w + spec.d);
  const vertex = new THREE.Vector3();
  root.updateMatrixWorld(true);

  function cast(limit, dx, dz, opacity, blur) {
    ctx.clearRect(0, 0, 640, 640);
    root.traverse(node => {
      if (!node.isMesh || !node.visible) return;
      const vertices = node.geometry.attributes.position;
      const indices = node.geometry.index;
      const count = indices ? indices.count : vertices.count;
      const points = [];
      for (let i = 0; i < vertices.count; i++) {
        vertex.fromBufferAttribute(vertices, i).applyMatrix4(node.matrixWorld);
        const x = vertex.x + vertex.y * dx;
        const z = vertex.z + vertex.y * dz;
        points.push([320 + scale * (x - z), 440 + scale * .5 * (x + z), vertex.y]);
      }
      const at = i => points[indices ? indices.getX(i) : i];
      for (let i = 0; i < count; i+=3) {
        const a = at(i), b = at(i+1), c = at(i+2);
        if (Math.min(a[2], b[2], c[2]) > limit) continue;
        ctx.beginPath();
        ctx.moveTo(a[0],a[1]);
        ctx.lineTo(b[0],b[1]);
        ctx.lineTo(c[0],c[1]);
        ctx.closePath();
        ctx.fill();
      }
    });
    target.filter = "blur("+blur+"px)";
    target.globalAlpha = opacity;
    target.drawImage(mask,0,0,320,320);
  }
  cast(Infinity, .35, -.068, .185, .78);
  cast(.17, .02, 0, .21, 1.45);
  target.filter = "none";
  target.globalAlpha = 1;
  target.globalCompositeOperation = "source-in";
  target.fillStyle = "#141b1a";
  target.fillRect(0,0,320,320);
  return out.toDataURL();
};
