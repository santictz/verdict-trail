// The five tracks of "From request to decision" fill up with the scroll. See specs/landing/page.md.
// Two pictures of the same scene, empty and after the run, share one canvas. Each track shows the second one as far as
// its evidence goes, so the movement is continuous and only two pictures are loaded. The identifiers and the claim are drawn over them.
(() => {
  // Per track, from the nearest to the farthest: how far along, then its two edges, x and y, as parts of the picture.
  const TRACKS = [
    [[0.0236, -0.6588, 1.4563, -0.598, 1.3193], [0.0472, -0.5623, 1.4264, -0.5109, 1.2933], [0.0707, -0.4697, 1.3971, -0.4271, 1.2679], [0.0943, -0.3805, 1.3684, -0.3464, 1.2428], [0.1179, -0.2948, 1.3398, -0.2686, 1.218], [0.1415, -0.2124, 1.3113, -0.1937, 1.1931], [0.1651, -0.1333, 1.2826, -0.1215, 1.168], [0.1886, -0.0574, 1.2536, -0.0523, 1.1427], [0.212, 0.0153, 1.2239, 0.0141, 1.1168], [0.2353, 0.0846, 1.1935, 0.0776, 1.0903], [0.2584, 0.1505, 1.1627, 0.1379, 1.0632], [0.2812, 0.2129, 1.1317, 0.195, 1.0357], [0.3038, 0.2714, 1.0994, 0.2487, 1.0071], [0.326, 0.3258, 1.066, 0.2989, 0.9773], [0.3478, 0.3761, 1.0314, 0.3454, 0.9465], [0.3693, 0.4222, 0.996, 0.3883, 0.9149], [0.3904, 0.4642, 0.96, 0.4277, 0.8825], [0.4112, 0.5024, 0.9234, 0.4637, 0.8495], [0.4316, 0.5369, 0.8867, 0.4965, 0.8161], [0.4516, 0.5679, 0.8499, 0.5263, 0.7824], [0.4713, 0.5956, 0.8136, 0.5533, 0.7489], [0.4907, 0.6205, 0.7782, 0.5777, 0.7158], [0.5097, 0.6427, 0.744, 0.6, 0.6834], [0.5284, 0.6629, 0.7114, 0.6205, 0.652], [0.5467, 0.6814, 0.6807, 0.6397, 0.622], [0.5648, 0.6987, 0.6522, 0.6579, 0.5937], [0.5826, 0.7151, 0.6258, 0.6755, 0.567], [0.6001, 0.7311, 0.6014, 0.6929, 0.5419], [0.6175, 0.7469, 0.5789, 0.7103, 0.5186], [0.6347, 0.7627, 0.5585, 0.728, 0.4971], [0.652, 0.7787, 0.5401, 0.7462, 0.4775], [0.6694, 0.7954, 0.5237, 0.7651, 0.4597], [0.6871, 0.813, 0.5091, 0.7852, 0.4439], [0.7051, 0.832, 0.4957, 0.8066, 0.4296], [0.7236, 0.8531, 0.4821, 0.8297, 0.4158], [0.7427, 0.8764, 0.4699, 0.8548, 0.4038], [0.7627, 0.9024, 0.4593, 0.8821, 0.3933], [0.7835, 0.931, 0.45, 0.9118, 0.3843], [0.8053, 0.9626, 0.4421, 0.9438, 0.3767], [0.8281, 0.9969, 0.4353, 0.9783, 0.3703], [0.8519, 1.0339, 0.4297, 1.0151, 0.3651], [0.8766, 1.0733, 0.4249, 1.054, 0.3607], [0.9021, 1.1151, 0.421, 1.0948, 0.3572], [0.9283, 1.1587, 0.4178, 1.1373, 0.3543], [0.955, 1.2039, 0.415, 1.1811, 0.3518], [0.982, 1.2503, 0.4124, 1.2259, 0.3496]],
    [[0.0236, -0.598, 1.3193, -0.5459, 1.2022], [0.0472, -0.5109, 1.2933, -0.4668, 1.179], [0.0707, -0.4271, 1.2679, -0.3905, 1.1563], [0.0943, -0.3464, 1.2428, -0.3168, 1.134], [0.1179, -0.2686, 1.218, -0.2458, 1.1118], [0.1415, -0.1937, 1.1931, -0.1773, 1.0897], [0.1651, -0.1215, 1.168, -0.1112, 1.0674], [0.1886, -0.0523, 1.1427, -0.0478, 1.0448], [0.212, 0.0141, 1.1168, 0.0131, 1.0218], [0.2353, 0.0776, 1.0903, 0.0713, 0.9982], [0.2584, 0.1379, 1.0632, 0.1266, 0.974], [0.2812, 0.195, 1.0357, 0.1789, 0.9491], [0.3038, 0.2487, 1.0071, 0.2282, 0.9233], [0.326, 0.2989, 0.9773, 0.2743, 0.8964], [0.3478, 0.3454, 0.9465, 0.3172, 0.8686], [0.3693, 0.3883, 0.9149, 0.357, 0.8399], [0.3904, 0.4277, 0.8825, 0.3938, 0.8105], [0.4112, 0.4637, 0.8495, 0.4276, 0.7803], [0.4316, 0.4965, 0.8161, 0.4586, 0.7497], [0.4516, 0.5263, 0.7824, 0.487, 0.7186], [0.4713, 0.5533, 0.7489, 0.5131, 0.6874], [0.4907, 0.5777, 0.7158, 0.537, 0.6562], [0.5097, 0.6, 0.6834, 0.5592, 0.6254], [0.5284, 0.6205, 0.652, 0.58, 0.5952], [0.5467, 0.6397, 0.622, 0.5997, 0.5658], [0.5648, 0.6579, 0.5937, 0.6188, 0.5377], [0.5826, 0.6755, 0.567, 0.6376, 0.5108], [0.6001, 0.6929, 0.5419, 0.6564, 0.4852], [0.6175, 0.7103, 0.5186, 0.6755, 0.4612], [0.6347, 0.728, 0.4971, 0.695, 0.4388], [0.652, 0.7462, 0.4775, 0.7153, 0.4181], [0.6694, 0.7651, 0.4597, 0.7366, 0.3992], [0.6871, 0.7852, 0.4439, 0.7589, 0.3823], [0.7051, 0.8066, 0.4296, 0.7826, 0.3672], [0.7236, 0.8297, 0.4158, 0.8077, 0.3535], [0.7427, 0.8548, 0.4038, 0.8345, 0.3416], [0.7627, 0.8821, 0.3933, 0.8632, 0.3314], [0.7835, 0.9118, 0.3843, 0.8937, 0.3227], [0.8053, 0.9438, 0.3767, 0.9263, 0.3155], [0.8281, 0.9783, 0.3703, 0.9609, 0.3095], [0.8519, 1.0151, 0.3651, 0.9975, 0.3046], [0.8766, 1.054, 0.3607, 1.0358, 0.3006], [0.9021, 1.0948, 0.3572, 1.0759, 0.2974], [0.9283, 1.1373, 0.3543, 1.1173, 0.2949], [0.955, 1.1811, 0.3518, 1.1598, 0.2928], [0.982, 1.2259, 0.3496, 1.203, 0.2909]],
    [[0.0236, -0.5459, 1.2022, -0.5009, 1.1009], [0.0472, -0.4668, 1.179, -0.4284, 1.0798], [0.0707, -0.3905, 1.1563, -0.3585, 1.0591], [0.0943, -0.3168, 1.134, -0.291, 1.0388], [0.1179, -0.2458, 1.1118, -0.2258, 1.0186], [0.1415, -0.1773, 1.0897, -0.1628, 0.9985], [0.1651, -0.1112, 1.0674, -0.1021, 0.9782], [0.1886, -0.0478, 1.0448, -0.0437, 0.9578], [0.212, 0.0131, 1.0218, 0.0122, 0.9369], [0.2353, 0.0713, 0.9982, 0.0656, 0.9156], [0.2584, 0.1266, 0.974, 0.1164, 0.8936], [0.2812, 0.1789, 0.9491, 0.1644, 0.8707], [0.3038, 0.2282, 0.9233, 0.2095, 0.8469], [0.326, 0.2743, 0.8964, 0.2518, 0.8223], [0.3478, 0.3172, 0.8686, 0.2913, 0.7968], [0.3693, 0.357, 0.8399, 0.3281, 0.7705], [0.3904, 0.3938, 0.8105, 0.3622, 0.7434], [0.4112, 0.4276, 0.7803, 0.3937, 0.7156], [0.4316, 0.4586, 0.7497, 0.4229, 0.6872], [0.4516, 0.487, 0.7186, 0.4498, 0.6582], [0.4713, 0.5131, 0.6874, 0.4748, 0.6289], [0.4907, 0.537, 0.6562, 0.4982, 0.5994], [0.5097, 0.5592, 0.6254, 0.5201, 0.5699], [0.5284, 0.58, 0.5952, 0.5411, 0.5407], [0.5467, 0.5997, 0.5658, 0.5614, 0.512], [0.5648, 0.6188, 0.5377, 0.5814, 0.484], [0.5826, 0.6376, 0.5108, 0.6013, 0.457], [0.6001, 0.6564, 0.4852, 0.6216, 0.4311], [0.6175, 0.6755, 0.4612, 0.6423, 0.4065], [0.6347, 0.695, 0.4388, 0.6637, 0.3833], [0.652, 0.7153, 0.4181, 0.6861, 0.3618], [0.6694, 0.7366, 0.3992, 0.7095, 0.342], [0.6871, 0.7589, 0.3823, 0.7341, 0.3241], [0.7051, 0.7826, 0.3672, 0.76, 0.3083], [0.7236, 0.8077, 0.3535, 0.787, 0.2947], [0.7427, 0.8345, 0.3416, 0.8154, 0.283], [0.7627, 0.8632, 0.3314, 0.8453, 0.2731], [0.7835, 0.8937, 0.3227, 0.8768, 0.2648], [0.8053, 0.9263, 0.3155, 0.9098, 0.2579], [0.8281, 0.9609, 0.3095, 0.9446, 0.2523], [0.8519, 0.9975, 0.3046, 0.9809, 0.2478], [0.8766, 1.0358, 0.3006, 1.0188, 0.2442], [0.9021, 1.0759, 0.2974, 1.0581, 0.2414], [0.9283, 1.1173, 0.2949, 1.0985, 0.2392], [0.955, 1.1598, 0.2928, 1.1398, 0.2375], [0.982, 1.203, 0.2909, 1.1817, 0.236]],
    [[0.0236, -0.5009, 1.1009, -0.4616, 1.0124], [0.0472, -0.4284, 1.0798, -0.3948, 0.9928], [0.0707, -0.3585, 1.0591, -0.3304, 0.9736], [0.0943, -0.291, 1.0388, -0.2681, 0.9547], [0.1179, -0.2258, 1.0186, -0.208, 0.9361], [0.1415, -0.1628, 0.9985, -0.15, 0.9174], [0.1651, -0.1021, 0.9782, -0.094, 0.8987], [0.1886, -0.0437, 0.9578, -0.0401, 0.8798], [0.212, 0.0122, 0.9369, 0.0114, 0.8607], [0.2353, 0.0656, 0.9156, 0.0606, 0.8411], [0.2584, 0.1164, 0.8936, 0.1071, 0.8207], [0.2812, 0.1644, 0.8707, 0.1511, 0.7993], [0.3038, 0.2095, 0.8469, 0.1924, 0.7771], [0.326, 0.2518, 0.8223, 0.2311, 0.7542], [0.3478, 0.2913, 0.7968, 0.2673, 0.7304], [0.3693, 0.3281, 0.7705, 0.3011, 0.7059], [0.3904, 0.3622, 0.7434, 0.3326, 0.6807], [0.4112, 0.3937, 0.7156, 0.3619, 0.6548], [0.4316, 0.4229, 0.6872, 0.3892, 0.6282], [0.4516, 0.4498, 0.6582, 0.4146, 0.601], [0.4713, 0.4748, 0.6289, 0.4384, 0.5733], [0.4907, 0.4982, 0.5994, 0.461, 0.5451], [0.5097, 0.5201, 0.5699, 0.4827, 0.5168], [0.5284, 0.5411, 0.5407, 0.5038, 0.4884], [0.5467, 0.5614, 0.512, 0.5246, 0.4603], [0.5648, 0.5814, 0.484, 0.5455, 0.4325], [0.5826, 0.6013, 0.457, 0.5666, 0.4055], [0.6001, 0.6216, 0.4311, 0.5883, 0.3794], [0.6175, 0.6423, 0.4065, 0.6106, 0.3543], [0.6347, 0.6637, 0.3833, 0.6339, 0.3306], [0.652, 0.6861, 0.3618, 0.6583, 0.3083], [0.6694, 0.7095, 0.342, 0.6839, 0.2877], [0.6871, 0.7341, 0.3241, 0.7106, 0.269], [0.7051, 0.76, 0.3083, 0.7385, 0.2526], [0.7236, 0.787, 0.2947, 0.7674, 0.2392], [0.7427, 0.8154, 0.283, 0.7974, 0.2278], [0.7627, 0.8453, 0.2731, 0.8285, 0.2182], [0.7835, 0.8768, 0.2648, 0.8608, 0.2102], [0.8053, 0.9098, 0.2579, 0.8943, 0.2037], [0.8281, 0.9446, 0.2523, 0.9292, 0.1985], [0.8519, 0.9809, 0.2478, 0.9654, 0.1944], [0.8766, 1.0188, 0.2442, 1.0029, 0.1912], [0.9021, 1.0581, 0.2414, 1.0414, 0.1888], [0.9283, 1.0985, 0.2392, 1.0809, 0.187], [0.955, 1.1398, 0.2375, 1.1211, 0.1856], [0.982, 1.1817, 0.236, 1.1616, 0.1844]],
    [[0.0236, -0.4616, 1.0124, -0.4269, 0.9344], [0.0472, -0.3948, 0.9928, -0.3651, 0.9159], [0.0707, -0.3304, 0.9736, -0.3054, 0.8978], [0.0943, -0.2681, 0.9547, -0.2478, 0.88], [0.1179, -0.208, 0.9361, -0.1922, 0.8624], [0.1415, -0.15, 0.9174, -0.1385, 0.8449], [0.1651, -0.094, 0.8987, -0.0867, 0.8274], [0.1886, -0.0401, 0.8798, -0.0369, 0.8097], [0.212, 0.0114, 0.8607, 0.0107, 0.7918], [0.2353, 0.0606, 0.8411, 0.056, 0.7735], [0.2584, 0.1071, 0.8207, 0.0987, 0.7544], [0.2812, 0.1511, 0.7993, 0.1389, 0.734], [0.3038, 0.1924, 0.7771, 0.1767, 0.713], [0.326, 0.2311, 0.7542, 0.212, 0.6913], [0.3478, 0.2673, 0.7304, 0.2451, 0.6689], [0.3693, 0.3011, 0.7059, 0.2761, 0.6458], [0.3904, 0.3326, 0.6807, 0.305, 0.622], [0.4112, 0.3619, 0.6548, 0.332, 0.5976], [0.4316, 0.3892, 0.6282, 0.3573, 0.5724], [0.4516, 0.4146, 0.601, 0.3811, 0.5467], [0.4713, 0.4384, 0.5733, 0.4037, 0.5203], [0.4907, 0.461, 0.5451, 0.4255, 0.4932], [0.5097, 0.4827, 0.5168, 0.4468, 0.4659], [0.5284, 0.5038, 0.4884, 0.468, 0.4383], [0.5467, 0.5246, 0.4603, 0.4893, 0.4106], [0.5648, 0.5455, 0.4325, 0.511, 0.3831], [0.5826, 0.5666, 0.4055, 0.5333, 0.3561], [0.6001, 0.5883, 0.3794, 0.5564, 0.3298], [0.6175, 0.6106, 0.3543, 0.5804, 0.3045], [0.6347, 0.6339, 0.3306, 0.6055, 0.2803], [0.652, 0.6583, 0.3083, 0.6319, 0.2574], [0.6694, 0.6839, 0.2877, 0.6595, 0.2361], [0.6871, 0.7106, 0.269, 0.6884, 0.2167], [0.7051, 0.7385, 0.2526, 0.7182, 0.1999], [0.7236, 0.7674, 0.2392, 0.7489, 0.1867], [0.7427, 0.7974, 0.2278, 0.7803, 0.1756], [0.7627, 0.8285, 0.2182, 0.8126, 0.1663], [0.7835, 0.8608, 0.2102, 0.8457, 0.1588], [0.8053, 0.8943, 0.2037, 0.8797, 0.1527], [0.8281, 0.9292, 0.1985, 0.9147, 0.1478], [0.8519, 0.9654, 0.1944, 0.9508, 0.1441], [0.8766, 1.0029, 0.1912, 0.9878, 0.1413], [0.9021, 1.0414, 0.1888, 1.0257, 0.1393], [0.9283, 1.0809, 0.187, 1.0644, 0.1378], [0.955, 1.1211, 0.1856, 1.1035, 0.1368], [0.982, 1.1616, 0.1844, 1.1428, 0.136]],
  ];
  // The nearest track is AC-01. It stops at STOP, and its black block ends at BLOCK.
  const STOP = 0.53;
  const BLOCK = 0.588;
  // Where in the scroll VerdictTrail starts to run the tests, where it is the turn of the person, and where the last track ends.
  const RUN = 0.4;
  const DECIDE = 0.84;
  const DONE = 0.86;
  // How many times as wide as high a window is. Up to NARROW the tracks stay low, under the text. From WIDE they start to need
  // another view, which is complete at WIDER, and beyond WIDEST they no longer fit.
  const NARROW = 1.55;
  const WIDE = 1.8;
  const WIDER = 2.4;
  const WIDEST = 4;
  // The middle of each track, with its width there: how far along, x, y, and the two sides of the width.
  const MIDDLES = TRACKS.map((points) => points.map(([at, ax, ay, bx, by]) => [at, (ax + bx) / 2, (ay + by) / 2, ax - bx, ay - by]));
  const GREY = "#596d8c";
  const journey = document.querySelector(".journey");
  const canvas = journey.querySelector("canvas");
  const stop = journey.querySelector(".stop");
  const after = journey.querySelector("img");
  const steps = [...journey.querySelectorAll("li")];
  const context = canvas.getContext("2d");
  const still = matchMedia("(prefers-reduced-motion: reduce)");
  const empty = new Image();
  let shown = null;
  let last = 0;
  let waiting = false;
  let ready = false;
  let broken = false;

  const part = (value, from, to) => Math.min(1, Math.max(0, (value - from) / (to - from)));
  const ease = (value) => value * value * (3 - 2 * value);
  const between = (from, to, value) => from + (to - from) * value;

  const live = () => journey.classList.contains("live");
  const stepAt = (progress) => (progress < RUN / 2 ? 0 : progress < RUN ? 1 : progress < DECIDE ? 2 : 3);

  function target() {
    const box = journey.getBoundingClientRect();
    return part(-box.top, 0, Math.max(1, box.height - innerHeight));
  }
  const wideness = (width, height) => part(width / height, WIDE, WIDER);
  // Where the picture is. The view starts close to the beginning of the tracks and ends with all of them.
  // A narrow or almost square window keeps them low, under the text. A wide one looks at them from the left, away from the text,
  // and as low as the identifier of AC-01 allows.
  function camera(progress, width, height) {
    const narrow = width < height * NARROW;
    const way = ease(part(progress, 0, 0.9));
    const wide = wideness(width, height);
    const zoom = between(narrow ? 1.1 : between(1.42, 1.3, wide), between(1, 1.25, wide), way);
    const fit = narrow ? Math.max((height * 0.66) / empty.naturalHeight, width / empty.naturalWidth) : Math.max(width / empty.naturalWidth, height / empty.naturalHeight);
    const w = empty.naturalWidth * fit * zoom;
    const h = empty.naturalHeight * fit * zoom;
    // A narrow window starts with the identifiers in its middle.
    const along = (width - w) * between(narrow ? 0.3 : 0.16, narrow ? 0.59 : 0.5, way) * (1 - wide);
    const x = narrow ? between(width * 0.5 - w * 0.494, along, ease(part(progress, 0.36, 0.7))) : along;
    const y = height - h + (narrow ? 0 : (h - height) * between(0.06, 0, way));
    if (!wide) return { x, y, w, h };
    const [, low] = middle({ x: 0, y: 0, w, h }, 0, label(progress, 0, wide));
    return { x, y: between(y, height * 0.92 - low, wide), w, h };
  }
  // Where each track comes into the window when the tests start. The movement is seen from the first moment.
  function entries(width, height) {
    const { x, y, w, h } = camera(RUN, width, height);
    return TRACKS.map((points) => points.find(([, , , bx, by]) => x + bx * w > 0 && y + by * h < height)[0] - 0.02);
  }
  // Where each track leaves the window when they all have finished. A narrow window shows less of them.
  function exits(width, height) {
    const { x, w } = camera(DONE, width, height);
    return TRACKS.map((points) => Math.min(0.95, (points.find(([, , , bx]) => x + bx * w > width) ?? [1])[0] + 0.02));
  }
  // How far each track has got. AC-01 stops at its block. The others go on to the end.
  function reach(progress, track, entry, exit) {
    if (progress <= RUN) return 0;
    const run = between(entry, exit, part(progress, RUN + track * 0.012, DONE));
    if (track) return progress >= DONE ? 1 : run;
    return run < STOP ? run : Math.min(BLOCK, STOP + (run - STOP) * 0.7);
  }
  function outline(points, end) {
    const left = [];
    const right = [];
    for (let i = 0; i < points.length; i++) {
      const [at, ax, ay, bx, by] = points[i];
      if (at > end) {
        if (!i) return null;
        const [before, cx, cy, dx, dy] = points[i - 1];
        const t = (end - before) / (at - before);
        left.push([between(cx, ax, t), between(cy, ay, t)]);
        right.push([between(dx, bx, t), between(dy, by, t)]);
        break;
      }
      left.push([ax, ay]);
      right.push([bx, by]);
    }
    return [left, right];
  }
  // A place in the middle of a track, in the pixels of the drawing, and the width of the track there.
  function middle({ x, y, w, h }, track, along) {
    const points = MIDDLES[track];
    let i = 1;
    while (i < points.length - 1 && points[i][0] <= along) i++;
    const [before, after] = [points[i - 1], points[i]];
    const t = (along - before[0]) / (after[0] - before[0]);
    return [x + w * between(before[1], after[1], t), y + h * between(before[2], after[2], t),
      Math.hypot(w * between(before[3], after[3], t), h * between(before[4], after[4], t))];
  }
  // Where the identifier of a track goes. It moves a little with the view, and in a wide window it is there from the start.
  const label = (progress, track, wide) => 0.451 + 0.033 * Math.max(wide, ease(part(progress, 0.4, 0.78))) + track * 0.009;
  // The identifiers come in from the farthest track to the nearest. They are dark, and white where the blue uncovers them.
  function identify(view, progress, proven, width, height) {
    const at = wideness(width, height);
    // A wide and low window does not have the height for letters as large as its tracks.
    const largest = height * between(0.09, 0.06, at);
    context.save();
    context.textAlign = "center";
    context.textBaseline = "middle";
    context.fillStyle = proven ? "#fff" : "#43526d";
    context.shadowColor = proven ? "#1633ab" : "#fff";
    for (let track = TRACKS.length - 1; track >= 0; track--) {
      const late = (TRACKS.length - 1 - track) * 0.033;
      const come = ease(part(progress, late - 0.07, late + 0.042));
      const along = label(progress, track, at) - (1 - come) * 0.064;
      const [x, y, wide] = middle(view, track, along);
      const [nextX, nextY] = middle(view, track, along + 0.006);
      context.save();
      context.globalAlpha = 0.14 + 0.86 * come;
      context.translate(x, y);
      context.rotate(Math.atan2(nextY - y, nextX - x));
      context.font = `600 ${Math.min(wide * 0.46, largest)}px "Geist Mono", ui-monospace, Menlo, monospace`;
      context.shadowOffsetY = wide * 0.035;
      context.fillText("AC-0" + (track + 1), 0, 0);
      context.restore();
    }
    context.restore();
  }
  // The claim of the agent: a dashed line that goes out from each identifier. The blue covers it as the tests prove it.
  function claim(view, progress, entry, exit, width, height) {
    const at = wideness(width, height);
    const said = ease(part(progress, 0.2, 0.316));
    if (!said) return;
    const reached = 0.041 + 0.44 * ease(part(progress, 0.2, 0.39));
    context.save();
    context.globalAlpha = said;
    context.lineWidth = view.w * 0.0018;
    context.setLineDash([view.w * 0.006, view.w * 0.005]);
    for (let track = 0; track < TRACKS.length; track++) {
      for (const way of [-1, 1]) {
        context.strokeStyle = track === 0 && way === 1 ? retreat(view, progress, entry, exit, width) : GREY;
        context.beginPath();
        for (let far = 0.041; far < reached; far += 0.003) {
          const along = label(progress, track, at) + way * far;
          if (along < 0.03 || along > 0.975) break;
          const [x, y] = middle(view, track, along);
          context.lineTo(x, y);
        }
        context.stroke();
      }
    }
    context.restore();
  }
  // Once AC-01 gets to its block, what was claimed beyond it goes back from the far end, with a soft edge.
  function retreat(view, progress, entry, exit, width) {
    const hit = between(RUN, DONE, (STOP - entry) / (exit - entry));
    const back = ease(part(progress, hit, Math.min(hit + 0.143, DECIDE - 0.005)));
    const start = middle(view, 0, STOP)[0];
    const right = Math.min(width, middle(view, 0, 0.9)[0]);
    const soft = Math.max(8, (right - start) * 0.38);
    const edge = between(right, start - soft, back);
    const wash = context.createLinearGradient(edge, 0, edge + soft, 0);
    wash.addColorStop(0, GREY);
    wash.addColorStop(1, GREY + "00");
    return wash;
  }
  // The lower side of the nearest track at a place of the window.
  function underside({ x, y, w, h }, at) {
    const next = Math.max(1, TRACKS[0].findIndex((point) => x + point[1] * w >= at));
    const [[, ax, ay], [, bx, by]] = [TRACKS[0][next - 1], TRACKS[0][next]];
    return y + h * between(ay, by, (at - x - ax * w) / ((bx - ax) * w));
  }
  // What the agent says, in a note beside the nearest track, or between the steps and the farthest one in a narrow window.
  function note(view, progress, width, height) {
    const said = ease(part(progress, 0.2, 0.316));
    const shows = said * (1 - ease(part(progress, 0.4, 0.51)));
    if (!shows) return;
    const narrow = width < height * NARROW;
    const [x, y, wide] = narrow ? middle(view, 4, 0.55) : middle(view, 0, 0.54);
    const size = Math.min(view.w * 0.019, width * 0.046, height * 0.05);
    // Inside the window, and below the track, which goes up to the right.
    const left = narrow ? width * 0.11 : Math.min(x + size * between(1.7, 7, wideness(width, height)), width - size * 5.8);
    const under = () => (steps.at(-1).getBoundingClientRect().bottom - canvas.getBoundingClientRect().top + 26) * height / canvas.clientHeight;
    const top = narrow ? Math.max(height * 0.456, under()) : Math.min(Math.max(y + size * 2.6, underside(view, left - size * 0.6) + size * 0.9), height - size * 3.2);
    context.save();
    context.globalAlpha = shows;
    context.strokeStyle = "#5e708f";
    context.lineWidth = size * 0.063;
    context.beginPath();
    context.moveTo(x, y + (narrow ? -1 : 1) * wide * 0.48);
    context.lineTo(left + size * (narrow ? 4 : 0), top + size * 0.9);
    context.stroke();
    context.translate(left, top + (1 - said) * size);
    context.fillStyle = "#fff";
    context.strokeStyle = "#c3cee0";
    context.shadowBlur = size * 0.8;
    context.shadowOffsetY = size * 0.3;
    context.shadowColor = "#32496b33";
    context.beginPath();
    context.roundRect(-size * 0.6, -size * 0.6, size * 6.05, size * 2.65, size * 0.36);
    context.fill();
    context.shadowColor = "transparent";
    context.stroke();
    context.fillStyle = "#52647f";
    context.font = `500 ${size * 0.53}px "Geist Mono", ui-monospace, Menlo, monospace`;
    context.fillText("AGENT", 0, size * 0.13);
    context.fillStyle = "#0b1220";
    context.font = `600 ${size * 1.12}px "Instrument Sans", Arial, sans-serif`;
    context.fillText("“Done.”", -size * 0.06, size * 1.52);
    context.restore();
  }
  function draw(progress) {
    // Five million pixels fill a 3440 × 1440 screen without stretching, and keep a larger or denser one fluid.
    const area = Math.max(1, canvas.clientWidth * canvas.clientHeight);
    const scale = Math.min(devicePixelRatio || 1, 2, Math.sqrt(5e6 / area));
    const width = Math.round(canvas.clientWidth * scale);
    const height = Math.round(canvas.clientHeight * scale);
    if (canvas.width !== width || canvas.height !== height) {
      canvas.width = width;
      canvas.height = height;
    }
    const view = camera(progress, width, height);
    const { x, y, w, h } = view;
    const starts = entries(width, height);
    const ends = exits(width, height);
    context.clearRect(0, 0, width, height);
    context.drawImage(empty, x, y, w, h);
    identify(view, progress, false, width, height);
    claim(view, progress, starts[0], ends[0], width, height);
    note(view, progress, width, height);
    context.save();
    context.beginPath();
    const fronts = [];
    TRACKS.forEach((points, track) => {
      const end = reach(progress, track, starts[track], ends[track]);
      const sides = end > 0 && outline(points, end);
      if (!sides) return;
      const [left, right] = sides;
      [...left, ...right.toReversed()].forEach(([px, py], i) =>
        context[i ? "lineTo" : "moveTo"](x + px * w, y + py * h));
      context.closePath();
      if (end < 1 && !(track === 0 && end >= STOP)) fronts.push([left.at(-1), right.at(-1)]);
    });
    context.clip();
    context.drawImage(after, x, y, w, h);
    identify(view, progress, true, width, height);
    // A pale cut at the front of each track that is still moving.
    context.strokeStyle = "#f7f9fd";
    context.lineWidth = w * 0.006;
    for (const [[ax, ay], [bx, by]] of fronts) {
      context.beginPath();
      context.moveTo(x + ax * w, y + ay * h);
      context.lineTo(x + bx * w, y + by * h);
      context.stroke();
    }
    context.restore();
    // The label of the block, under it and inside the window.
    const ratio = canvas.clientWidth / width;
    const left = Math.min((x + 0.705 * w) * ratio, canvas.clientWidth - stop.offsetWidth - 16);
    stop.style.translate = `${left}px ${(y + (width < height * NARROW ? 0.859 : 0.69) * h) * ratio}px`;
  }
  function frame(now) {
    waiting = false;
    // The movement can stop between two frames.
    if (!live()) return;
    const wanted = target();
    // Wheels move in jumps. The drawing follows them in about a sixth of a second.
    const elapsed = Math.min(64, now - last || 16);
    last = now;
    const near = shown === null || Math.abs(wanted - shown) < 0.0004;
    shown = near ? wanted : shown + (wanted - shown) * (1 - Math.exp(-elapsed / 70));
    draw(shown);
    const step = stepAt(shown);
    steps.forEach((item, i) => item.classList.toggle("on", i === step));
    stop.classList.toggle("on", step === 3);
    if (!near) request();
    else last = 0;
  }
  function request() {
    if (waiting || !ready || !live()) return;
    waiting = true;
    requestAnimationFrame(frame);
  }
  // The small height of a phone, with its bars, does not change with the scroll.
  const probe = document.createElement("div");
  probe.style.cssText = "position:fixed;visibility:hidden;width:0;height:100svh";
  journey.append(probe);
  // The text needs a window that is not too low or too wide to stay off the tracks.
  const fits = () => probe.offsetHeight >= 640 && innerWidth <= probe.offsetHeight * WIDEST;
  const size = () => innerWidth + "x" + probe.offsetHeight;
  let known = size();
  // How far the reader is in the section, or null if the middle of the window is outside it. A little before the start it is less than 0,
  // and a little after the end more than 1. Where nothing moves, the step in the middle of the window says it.
  let place = null;
  function remember() {
    // A new size moves everything. The place is the one from before it.
    if (size() !== known) return;
    const box = journey.getBoundingClientRect();
    const middle = innerHeight / 2;
    if (box.top > middle || box.bottom < middle) {
      place = null;
      return;
    }
    if (live()) {
      place = -box.top / (box.height - innerHeight);
      return;
    }
    const far = steps.map((item) => Math.abs(center(item) - middle));
    const step = far.indexOf(Math.min(...far));
    if (place === null || stepAt(place) !== step) place = [RUN / 4, RUN * 0.75, (RUN + DECIDE) / 2, (DECIDE + 1) / 2][step];
  }
  const center = (item) => {
    const { top, height } = item.getBoundingClientRect();
    return top + height / 2;
  };
  // The section is much taller while it moves. A change of its height leaves the reader in the same step, or in the same
  // place below it.
  function keep(change) {
    const before = journey.getBoundingClientRect();
    change();
    const now = journey.getBoundingClientRect();
    let by = 0;
    if (place !== null) by = live() ? now.top + place * (now.height - innerHeight) : center(steps[stepAt(place)]) - innerHeight / 2;
    else if (before.top < 0) by = now.bottom - before.bottom;
    if (by) scrollBy({ top: by, behavior: "instant" });
  }
  const move = (on) => keep(() => journey.classList.toggle("live", on));
  // Without the class "live" the section is the last picture with its four steps, as without JavaScript.
  let first = true;
  async function start() {
    const on = !still.matches && !broken && fits();
    const same = known === size();
    known = size();
    if (on === live()) {
      if (!same) keep(() => {});
      request();
      return;
    }
    shown = null;
    // On the way back the browser restores a place that already counts the full height of the section, sometimes before this script runs.
    const [visit] = performance.getEntriesByType("navigation");
    if (first && on && visit && visit.type !== "navigate") {
      journey.classList.add("live");
      remember();
    } else move(on);
    first = false;
    if (!on) return;
    after.loading = "eager";
    if (!empty.src) empty.src = "verdict-trail-empty.webp";
    try {
      await Promise.all([empty.decode(), after.decode().catch(error => {
        missingPicture();
        throw error;
      })]);
    } catch {
      broken = true;
      move(false);
      return;
    }
    ready = true;
    request();
  }
  // Without its last picture, the section keeps only the steps.
  const missingPicture = () => {
    if (!journey.classList.contains("bare")) keep(() => journey.classList.add("bare"));
  };
  after.addEventListener("error", missingPicture);
  if (after.complete && !after.naturalWidth) missingPicture();
  // A canvas does not wait for its fonts.
  Promise.all(['600 20px "Geist Mono"', '600 20px "Instrument Sans"'].map((font) => document.fonts.load(font))).then(request, () => {});
  still.addEventListener("change", start);
  addEventListener("scroll", () => {
    remember();
    request();
  }, { passive: true });
  addEventListener("resize", start);
  start();
})();
