// Small native helpers for the people pipeline: z-buffer raster and position based cloth. gcc -O3 -shared -fPIC -o fast.so fast.c -lm
#include <math.h>
#include <string.h>
#include <stdlib.h>
// screen-space vertices (x px, y px, depth, 1/w); writes nearest triangle id and barycentrics (perspective correct)
void raster(const float *v, const int *t, int nt, int W, int H, float *zb, int *id, float *bary, int cull) {
  for (int k = 0; k < nt; k++) {
    const float *a = v + 4 * t[3 * k], *b = v + 4 * t[3 * k + 1], *c = v + 4 * t[3 * k + 2];
    float ar = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1]);
    if (fabsf(ar) < 1e-9f) continue; if (cull * ar < 0) continue;
    if (a[3] <= 0 || b[3] <= 0 || c[3] <= 0) continue;
    int x0 = (int)floorf(fminf(a[0], fminf(b[0], c[0]))), x1 = (int)ceilf(fmaxf(a[0], fmaxf(b[0], c[0])));
    int y0 = (int)floorf(fminf(a[1], fminf(b[1], c[1]))), y1 = (int)ceilf(fmaxf(a[1], fmaxf(b[1], c[1])));
    if (x0 < 0) x0 = 0; if (y0 < 0) y0 = 0; if (x1 > W - 1) x1 = W - 1; if (y1 > H - 1) y1 = H - 1;
    float ia = 1 / ar;
    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) {
      float px = x + .5f, py = y + .5f;
      float w1 = ((px - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (py - a[1])) * ia;
      float w2 = ((b[0] - a[0]) * (py - a[1]) - (px - a[0]) * (b[1] - a[1])) * ia;
      float w0 = 1 - w1 - w2;
      if (w0 < -1e-5f || w1 < -1e-5f || w2 < -1e-5f) continue;
      float z = w0 * a[2] + w1 * b[2] + w2 * c[2]; int i = y * W + x;
      if (z >= zb[i]) continue; zb[i] = z; id[i] = k;
      float q0 = w0 * a[3], q1 = w1 * b[3], q2 = w2 * c[3], s = q0 + q1 + q2; bary[2 * i] = q1 / s; bary[2 * i + 1] = q2 / s;
    }
  }
}
static float samp(const float *g, const int *n, const float *o, float h, const float *p, float *grad) {
  float f[3]; int i[3];
  for (int a = 0; a < 3; a++) { f[a] = (p[a] - o[a]) / h; if (f[a] < 0 || f[a] >= n[a] - 1.001f) return 1; i[a] = (int)f[a]; f[a] -= i[a]; }
  float c[8]; for (int k = 0; k < 8; k++) c[k] = g[((i[0] + (k & 1)) * n[1] + i[1] + ((k >> 1) & 1)) * n[2] + i[2] + (k >> 2)];
  float x = f[0], y = f[1], z = f[2];
#define L(a, b, t) ((a) + ((b) - (a)) * (t))
  float c00 = L(c[0], c[1], x), c10 = L(c[2], c[3], x), c01 = L(c[4], c[5], x), c11 = L(c[6], c[7], x);
  grad[0] = L(L(c[1] - c[0], c[3] - c[2], y), L(c[5] - c[4], c[7] - c[6], y), z);
  grad[1] = L(c10 - c00, c11 - c01, z); grad[2] = L(c01, c11, y) - L(c00, c10, y);
  return L(L(c00, c10, y), L(c01, c11, y), z);
}
// x: n*3 positions, im inverse mass, e: ne pairs with rest length and stiffness, sdf grid (nx,ny,nz) origin o, cell h
void cloth(float *x, const float *im, int n, const int *e, const float *rl, const float *ks, int ne, const float *g, const int *gn, const float *go, float gh,
           float thick, float fric, float grav, float damp, int steps, int iters, float dt, float selfd) {
  float *p = malloc(n * 12), *v = calloc(n * 3, 4);
  int hs = 1 << 16, *head = malloc(hs * 4), *next = malloc(n * 4);
  for (int s = 0; s < steps; s++) {
    for (int i = 0; i < n; i++) for (int a = 0; a < 3; a++) { if (im[i] > 0 && a == 1) v[3 * i + 1] -= grav * dt; v[3 * i + a] *= damp; p[3 * i + a] = x[3 * i + a] + (im[i] > 0 ? v[3 * i + a] * dt : 0); }
    if (selfd > 0) { memset(head, -1, hs * 4);
#define HSH(a, b, c) (((a) * 73856093 ^ (b) * 19349663 ^ (c) * 83492791) & (hs - 1))
      for (int i = 0; i < n; i++) { int q = HSH((int)floorf(p[3 * i] / selfd), (int)floorf(p[3 * i + 1] / selfd), (int)floorf(p[3 * i + 2] / selfd)); next[i] = head[q]; head[q] = i; } }
    for (int it = 0; it < iters; it++) {
      for (int k = 0; k < ne; k++) {
        int a = e[2 * k], b = e[2 * k + 1]; float w = im[a] + im[b]; if (w <= 0) continue;
        float *pa = p + 3 * a, *pb = p + 3 * b, d[3] = {pb[0] - pa[0], pb[1] - pa[1], pb[2] - pa[2]};
        float l = sqrtf(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]) + 1e-9f, c = (l - rl[k]) / l * ks[k] / w;
        for (int j = 0; j < 3; j++) { pa[j] += im[a] * c * d[j]; pb[j] -= im[b] * c * d[j]; }
      }
      if (selfd > 0 && it == iters - 1) for (int i = 0; i < n; i++) { if (im[i] <= 0) continue; int cx = floorf(p[3 * i] / selfd), cy = floorf(p[3 * i + 1] / selfd), cz = floorf(p[3 * i + 2] / selfd);
        for (int q = 0; q < 27; q++) for (int j = head[HSH(cx + q % 3 - 1, cy + q / 3 % 3 - 1, cz + q / 9 - 1)]; j >= 0; j = next[j]) { if (j <= i) continue;
          float d[3] = {p[3 * j] - p[3 * i], p[3 * j + 1] - p[3 * i + 1], p[3 * j + 2] - p[3 * i + 2]}, l2 = d[0] * d[0] + d[1] * d[1] + d[2] * d[2]; if (l2 >= selfd * selfd || l2 < 1e-12f) continue;
          float l = sqrtf(l2), c = (selfd - l) / l * .5f; for (int a = 0; a < 3; a++) { p[3 * i + a] -= c * d[a]; if (im[j] > 0) p[3 * j + a] += c * d[a]; } } }
      for (int i = 0; i < n; i++) { if (im[i] <= 0) continue; float gr[3], d = samp(g, gn, go, gh, p + 3 * i, gr);
        if (d < thick) { float l = sqrtf(gr[0] * gr[0] + gr[1] * gr[1] + gr[2] * gr[2]) + 1e-9f, nn[3] = {gr[0] / l, gr[1] / l, gr[2] / l}; for (int a = 0; a < 3; a++) p[3 * i + a] += (thick - d) * nn[a];
          float m[3], dn = 0; for (int a = 0; a < 3; a++) { m[a] = p[3 * i + a] - x[3 * i + a]; dn += m[a] * nn[a]; } for (int a = 0; a < 3; a++) p[3 * i + a] -= fric * (m[a] - dn * nn[a]); } }
    }
    for (int i = 0; i < 3 * n; i++) { v[i] = (p[i] - x[i]) / dt; x[i] = p[i]; }
  }
  free(p); free(v); free(head); free(next);
}
