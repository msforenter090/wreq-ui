// Draws the 3D view with the library 3d-force-graph. What there is to draw, and what stays bright, is decided in GraphData.cs.
const lessMotion = matchMedia("(prefers-reduced-motion: reduce)");
const MIDDLE = "";
let space, graph, sizes, frame, dots, isPlaced;

/** Fails in a browser without WebGL. Returns whether the tree turns: when the user has not chosen, the computer decides. */
export function start(box, page, turns) {
  [space, dots, isPlaced] = [box, new Map(), false];
  graph = new ForceGraph3D(box, { controlType: "orbit" });
  const width = line => line.isSuspect ? 3 : 1;
  graph.backgroundColor(color("space")).showNavInfo(false).enableNodeDrag(false)
    .nodeVal("size").nodeRelSize(5).nodeOpacity(1).nodeResolution(16).nodeLabel(dot => words(dot.name))
    .linkSource("from").linkTarget("to").linkOpacity(1).linkWidth(width).linkCurvature(line => line.kind === "Cross" ? .35 : 0)
    // Without this, version 1.82 loses the curves when only colors change.
    .optimizeLinkRendering(true)
    // The places are found before anything is shown, and are the same for the same project.
    .d3AlphaDecay(.05).warmupTicks(130).cooldownTicks(0).onEngineStop(showAll)
    .onNodeClick(dot => dot.kind === "Item" ? page.invokeMethodAsync("SelectAsync", dot.id) : moveTo(dot.id));
  // The paths are further apart than their items, so that they can be told from each other.
  graph.d3Force("link").distance(line => line.to === MIDDLE ? 110 : 30);

  sizes = new ResizeObserver(() => graph.width(box.clientWidth).height(box.clientHeight));
  sizes.observe(box);
  frame = requestAnimationFrame(placeLabels);
  return turn(turns ?? !lessMotion.matches);
}

export function draw(newDots, lines) {
  dots = new Map(newDots.map(dot => [dot.id, dot]));
  graph.graphData({ nodes: newDots, links: lines });
}

// From here, every dot stays in the picture while the tree turns. The library calls this once before there are dots.
function showAll() {
  const middle = dots.get(MIDDLE);
  if (isPlaced || middle?.x === undefined) {
    return;
  }

  isPlaced = true;
  const up = Math.tan(graph.camera().fov / 2 * Math.PI / 180);
  const aside = Math.sin(Math.atan(up * space.clientWidth / space.clientHeight));
  const away = Math.max(120, ...[...dots.values()].map(dot => {
    const around = Math.hypot(dot.x - middle.x, dot.z - middle.z);
    return Math.max(Math.abs(dot.y - middle.y) / up + around, around / aside);
  }));
  graph.cameraPosition({ x: middle.x, y: middle.y, z: middle.z + away * 1.05 }, middle);
}

/** Dims everything but these dots and the lines between them. */
export function show(bright, selected) {
  const ids = bright && new Set(bright);
  const isBright = line => !ids || (ids.has(line.from) && ids.has(line.to));
  const [paths, dim, middle, suspect, cross, tree] = [
    [0, 1, 2, 3, 4, 5, 6].map(path => color(`path-${path}`)), ...["dimmed", "middle", "suspect-line", "cross-line", "tree-line"].map(color)];
  graph.nodeColor(dot => ids && !ids.has(dot.id) ? dim : paths[dot.color] ?? middle)
    .linkColor(line => !isBright(line) ? dim : line.isSuspect ? suspect : line.kind === "Cross" ? cross : tree)
    .linkDirectionalParticles(line => line.isSuspect && isBright(line) && !lessMotion.matches ? 2 : 0).linkDirectionalParticleWidth(6);
  if (dots.get(selected)?.x !== undefined && !isInside(place(dots.get(selected)))) {
    moveTo(selected);
  }
}

export function turn(turns) {
  graph.controls().autoRotateSpeed = .6;
  return graph.controls().autoRotate = turns;
}

/** Moves closer to a dot, from the side where the user is. */
export function moveTo(id) {
  const [dot, from] = [dots.get(id), graph.camera().position];
  const part = 200 / distance(from, dot);
  const at = axis => dot[axis] + (from[axis] - dot[axis]) * part;
  graph.cameraPosition({ x: at("x"), y: at("y"), z: at("z") }, { x: dot.x, y: dot.y, z: dot.z }, lessMotion.matches ? 0 : 800);
}

export function stop() {
  cancelAnimationFrame(frame);
  sizes?.disconnect();
  graph?.renderer().forceContextLoss();
  graph?._destructor();
  graph = undefined;
}

const distance = (one, other) => Math.hypot(one.x - other.x, one.y - other.y, one.z - other.z);

// The colors have their names in app.css.
function color(name) {
  space.style.color = `var(--${name})`;
  return getComputedStyle(space).color;
}

// A title is somebody's text, so it must not get in as HTML.
function words(text) {
  const label = document.createElement("span");
  label.textContent = text;
  return label;
}

/** Where a dot is in the picture. Null when it is behind the user. */
function place({ x, y, z }) {
  const [eye, middle] = [graph.camera().position, graph.controls().target];
  const isAhead = (x - eye.x) * (middle.x - eye.x) + (y - eye.y) * (middle.y - eye.y) + (z - eye.z) * (middle.z - eye.z) > 0;
  return isAhead ? graph.graph2ScreenCoords(x, y, z) : null;
}

const isInside = at => at && at.x > 0 && at.y > 0 && at.x < space.clientWidth && at.y < space.clientHeight;

// The labels are part of the page, so they can be read and used with the keyboard. They follow their dots. Where two are on
// each other, that of the nearer path can be seen, but first of all the selected item and the project.
function placeLabels() {
  const eye = graph.camera().position;
  const labels = [...space.parentElement.querySelectorAll("[data-dot]")].map(label => {
    const dot = dots.get(label.dataset.dot);
    const at = dot?.x === undefined ? null : place(dot);
    const order = label.matches(".selected") ? -2 : label.matches("button") && at ? distance(dot, eye) : -1;
    return { label, at, order, width: label.offsetWidth, height: label.offsetHeight };
  }).sort((one, other) => one.order - other.order);

  // A label begins 8 pixels beside its dot. No other one may lie on the selected dot itself.
  const selected = labels.find(({ label, at }) => at && label.matches(".selected"));
  const seen = selected ? [{ x: selected.at.x - 8, y: selected.at.y - 16, width: 24 }] : [];
  for (const { label, at, width, height } of labels) {
    label.hidden = !isInside(at);
    label.style.translate = at && `${at.x}px ${at.y}px`;
    const isCovered = seen.some(other => at && Math.abs(at.x + width / 2 - other.x) < (width + other.width) / 2 && Math.abs(at.y - other.y) < height);
    label.classList.toggle("covered", isCovered);
    if (!label.hidden && !isCovered) {
      seen.push({ x: at.x + width / 2, y: at.y, width });
    }
  }

  frame = requestAnimationFrame(placeLabels);
}
