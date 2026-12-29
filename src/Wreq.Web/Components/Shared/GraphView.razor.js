// Draws the 3D view with 3d-force-graph. GraphView.razor sends what to draw and which nodes are bright; clicks go back to it.
const HUES = ['#5ccfff', '#b79bff', '#ffd561', '#5fe3b0', '#ff93d2', '#c3e86a', '#c9d2dc'];
const RED = '#ff5a4a';

export const prefersNoMotion = () => matchMedia('(prefers-reduced-motion: reduce)').matches;

// Rejects when the library cannot be loaded or the browser has no WebGL.
export async function create(canvas, labels, page, data, view, turning) {
    await import('/lib/3d-force-graph/3d-force-graph.min.js');
    const graph = new Graph(canvas, labels, page, turning);
    graph.load(data, view);
    addGlow(graph);
    return graph;
}

// Only the glow is missing when this fails.
async function addGlow(graph) {
    try {
        const { UnrealBloomPass } = await import('/lib/three/postprocessing/UnrealBloomPass.js');
        graph.glow = new UnrealBloomPass(undefined, graph.brightness, 0.55, 0.12);
        graph.drawing.postProcessingComposer().addPass(graph.glow);
        graph.drawing.backgroundColor('#010101'); // the glow brightens it to the color of the stage
    } catch (error) {
        console.warn('The 3D view has no glow.', error);
    }
}

class Graph {
    nodes = [];
    links = [];
    names = [];
    lit = null;
    selected = null;
    calm = prefersNoMotion();
    brightness = 0.75;

    constructor(canvas, labels, page, turning) {
        this.canvas = canvas;
        this.labels = labels;
        this.turning = turning;
        const select = id => page.invokeMethodAsync('SelectAsync', id);
        const drawing = this.drawing = new globalThis.ForceGraph3D(canvas, { controlType: 'orbit' })
            .backgroundColor('#090a0c').showNavInfo(false).enableNodeDrag(false)
            .nodeOpacity(1).nodeResolution(18).nodeRelSize(2.9).nodeVal(size).nodeLabel(tooltip)
            .linkOpacity(1).linkResolution(8).linkCurvature(l => l.kind === 'cross' ? 0.35 : 0).linkCurveRotation(l => l.turn)
            .linkDirectionalParticles(l => l.suspect && !this.calm ? 2 : 0).linkDirectionalParticleWidth(3.4).linkDirectionalParticleSpeed(0.012)
            .onNodeHover(n => canvas.style.cursor = n ? 'pointer' : 'grab')
            .onNodeClick(n => n.kind === 'item' ? select(n.id) : n.kind === 'path' ? this.frame(this.nodes.filter(o => o.branch === n.branch)) : this.showAll())
            .onBackgroundClick(() => this.selected && select(null))
            .warmupTicks(260).cooldownTicks(0);

        drawing.d3Force('center', null);
        drawing.d3Force('charge').strength(n => n.kind === 'path' ? -150 : n.kind === 'project' || n.level === 0 ? -75 : -22);
        drawing.d3Force('link')
            .distance(l => l.source.kind === 'project' ? 95 : l.kind === 'cross' ? 120 : l.target.level > 0 ? 17 : 38)
            .strength(l => l.kind === 'cross' ? 0.004 : l.target.level > 0 ? 1 : 0.8);
        Object.assign(drawing.controls(), { autoRotateSpeed: 0.5, minDistance: 30, maxDistance: 4000 });
        drawing.cameraPosition({ x: 0, y: 120, z: 500 });

        this.resized = new ResizeObserver(() => {
            drawing.width(canvas.clientWidth).height(canvas.clientHeight);
            if (!this.moved) {
                this.frame(this.framed ?? this.focus(), 0);
            }
        });
        this.resized.observe(canvas);
        drawing.controls().addEventListener('start', () => this.moved = true); // from now on the user decides what is in view
        const tick = () => {
            this.placeNames();
            this.next = requestAnimationFrame(tick);
        };
        tick();
    }

    // Draws a project, or its newer state: nodes that were there before start where they were.
    load(data, view) {
        const before = new Map(this.nodes.map(n => [n.id, n]));
        this.nodes = data.nodes.map(n => {
            const old = before.get(n.id);
            const place = n.kind === 'project' ? { fx: 0, fy: 0, fz: 0 } : old ? { x: old.x, y: old.y, z: old.z } : {};
            return { ...n, ...place, color: n.branch < 0 ? '#ffffff' : HUES[n.branch % HUES.length] };
        });
        const nodes = new Map(this.nodes.map(n => [n.id, n]));
        this.links = data.links.map((l, k) => ({ source: nodes.get(l.from), target: nodes.get(l.to), kind: l.kind, suspect: l.suspect, turn: k * 0.7 }));
        this.apply(view);
        this.drawing.width(this.canvas.clientWidth).height(this.canvas.clientHeight).graphData({ nodes: this.nodes, links: this.links });

        // The library places the nodes a moment later.
        const placed = () => {
            if (this.gone) {
                return;
            }
            if (this.nodes.some(n => n.x === undefined || !n.__threeObj)) {
                requestAnimationFrame(placed);
            } else if (before.size === 0 || this.waiting) {
                this.frame(this.focus(), before.size === 0 ? 0 : 900);
            }
        };
        placed();
    }

    show(view) {
        const before = this.selected;
        this.apply(view);
        if (this.selected !== before) {
            this.frame(this.focus());
        }
    }

    showAll() {
        this.frame(this.nodes);
    }

    turn(on) {
        this.turning = on;
        this.drawing.controls().autoRotate = on && !this.selected;
    }

    dispose() {
        this.gone = true;
        cancelAnimationFrame(this.next);
        this.resized.disconnect();
        this.drawing._destructor();
        this.canvas.replaceChildren();
        this.labels.replaceChildren();
    }

    // Colors, names and turning for what is selected and bright.
    apply(view) {
        this.selected = view.selected;
        this.lit = view.lit && new Set(view.lit);
        this.brightness = this.selected ? 0.3 : 0.75; // the camera is close to a selected item, where the glow would hide it
        if (this.glow) {
            this.glow.strength = this.brightness;
        }
        const bright = n => !this.lit || this.lit.has(n.id);
        this.drawing
            .nodeColor(n => n.id === this.selected ? '#ffffff' : n.color + (!bright(n) ? '1c' : n.level > 0 ? 'b0' : 'ff'))
            .linkColor(l => {
                // With an item selected only its own links are bright, not those between its neighbors.
                const on = !this.lit || (bright(l.source) && bright(l.target) && (!this.selected || l.source.id === this.selected || l.target.id === this.selected));
                return l.suspect ? RED + (on ? 'ff' : '50') : l.kind === 'cross' ? (on ? '#ffffffb0' : '#ffffff10') : l.target.color + (on ? '90' : '12');
            })
            .linkWidth(l => l.suspect ? 2 : l.kind === 'cross' ? 1.3 : l.target.level > 0 ? 0.9 : 1.6);
        this.turn(this.turning);

        // Paths always have a name; items while a few of them are bright.
        const items = this.lit && this.lit.size <= 40 ? this.nodes.filter(n => this.lit.has(n.id)) : [];
        this.names = [...this.nodes.filter(n => n.kind !== 'item'), ...items].map(node => {
            const element = document.createElement('span');
            element.textContent = node.title;
            element.className = node.kind;
            element.style.color = node.kind === 'item' ? '#ffffff' : node.color;
            element.style.opacity = node.kind === 'path' && this.lit ? 0.5 : 1;
            return { node, element };
        });
        this.labels.replaceChildren(...this.names.map(n => n.element));
        for (const name of this.names) {
            name.width = name.element.offsetWidth;
            name.height = name.element.offsetHeight;
        }
        const rank = n => n.id === this.selected ? 0 : n.kind === 'project' ? 1 : n.kind === 'item' ? 2 : 3;
        this.names.sort((a, b) => rank(a.node) - rank(b.node));
    }

    // Puts the names next to their nodes. Where two would overlap, the less important one is hidden.
    placeNames() {
        const camera = this.drawing.camera(), ahead = camera.getWorldDirection(camera.position.clone());
        const [width, height] = [this.drawing.width(), this.drawing.height()], taken = [];
        for (const { node, element, width: w, height: h } of this.names) {
            let free = false;
            if (node.x !== undefined) {
                const at = this.drawing.graph2ScreenCoords(node.x, node.y, node.z), x = at.x + 10, y = at.y - h / 2;
                const depth = (node.x - camera.position.x) * ahead.x + (node.y - camera.position.y) * ahead.y + (node.z - camera.position.z) * ahead.z;
                free = depth > 0 && x > 0 && y > 0 && x + w < width && y + h < height &&
                    !taken.some(o => x < o.x + o.w + 4 && o.x < x + w + 4 && y < o.y + o.h + 2 && o.y < y + h + 2);
                if (free) {
                    element.style.transform = `translate(${x}px, ${y}px)`;
                    taken.push({ x, y, w, h });
                }
            }
            element.style.visibility = free ? 'visible' : 'hidden';
        }
    }

    // What the camera looks at: the selected item with its neighbors, or everything.
    focus() {
        const near = new Set([this.selected]);
        for (const l of this.links) {
            if (l.kind !== 'branch' && l.source.id === this.selected) near.add(l.target.id);
            if (l.kind !== 'branch' && l.target.id === this.selected) near.add(l.source.id);
        }
        return this.selected ? this.nodes.filter(n => near.has(n.id)) : this.nodes;
    }

    // Moves the camera so that these nodes fill the view. Branches grow outward, so a part of the tree is seen from the side:
    // from outside, its nodes would be behind each other.
    frame(nodes, time = 900) {
        this.framed = nodes;
        this.moved = false;
        const [width, height] = [this.canvas.clientWidth, this.canvas.clientHeight];
        this.waiting = nodes.some(n => n.x === undefined); // a new item, which gets its place a moment later
        if (!width || !height || nodes.length === 0 || this.waiting) {
            return;
        }
        const mean = axis => nodes.reduce((sum, n) => sum + n[axis], 0) / nodes.length;
        const center = { x: mean('x'), y: mean('y'), z: mean('z') }, whole = nodes.length === this.nodes.length;
        const radius = Math.max(65, ...nodes.map(n => Math.hypot(n.x - center.x, n.y - center.y, n.z - center.z) + 8));
        const tall = this.drawing.camera().fov * Math.PI / 360, wide = Math.atan(Math.tan(tall) * width / height);
        const distance = radius / Math.sin(Math.min(tall, wide)) * (whole ? 0.8 : 1.08);
        const from = this.drawing.cameraPosition(), axes = ['x', 'y', 'z'];
        let way = axes.map(axis => from[axis] - center[axis]);
        const outward = axes.map(axis => center[axis]), far = Math.hypot(...outward);
        if (!whole && far > 30) {
            const along = way.reduce((sum, w, k) => sum + w * outward[k], 0) / far ** 2;
            const side = way.map((w, k) => w - outward[k] * along), size = Math.hypot(...side) || 1;
            way = side.map((s, k) => s / size + outward[k] / far * 0.35);
        }
        const length = Math.hypot(...way) || 1;
        this.drawing.cameraPosition(
            { x: center.x + way[0] / length * distance, y: center.y + way[1] / length * distance, z: center.z + way[2] / length * distance },
            center, this.calm ? 0 : time);
    }
}

// The volume of a dot, so that the size grows slowly with how much depends on it.
function size(node) {
    return node.kind === 'project' ? 22 : node.kind === 'path' ? 5 : node.level === 0 ? 5 + node.weight * 1.5 : 1.1 + node.weight * 0.3;
}

// As an element and not as text, because the library would read text as HTML.
function tooltip(node) {
    const element = document.createElement('div');
    element.className = 'tip';
    element.textContent = node.title;
    return element;
}
