/*
 * Generates the expected values in tests/Sim.Tests/SimRandomTests.cs.
 *
 * Provenance:
 *   - sm_next() is next() from https://prng.di.unimi.it/splitmix64.c (renamed only).
 *   - rotl() and next() are verbatim from https://prng.di.unimi.it/xoshiro256starstar.c.
 *     Both are public domain (Sebastiano Vigna, David Blackman).
 *   - seed() follows the authors' advice: fill the state with SplitMix64 outputs.
 *   - bounded() is OUR OWN transcription of Lemire's method (https://arxiv.org/abs/1805.10941)
 *     using native __uint128_t. It checks the C# port and its hand-written 128-bit maths, but
 *     it is not an independent check of our reading of Lemire's algorithm.
 *
 * Regenerate: gcc -O2 -Wall -o /tmp/simrandom_vectors simrandom_vectors.c && /tmp/simrandom_vectors
 * Not compiled by the .NET build.
 */
#include <stdint.h>
#include <stdio.h>
#include <inttypes.h>
/* ---- verbatim from splitmix64.c (renamed) ---- */
static uint64_t x; /* The state can be seeded with any value. */

uint64_t sm_next(void) {
	uint64_t z = (x += 0x9e3779b97f4a7c15);
	z = (z ^ (z >> 30)) * 0xbf58476d1ce4e5b9;
	z = (z ^ (z >> 27)) * 0x94d049bb133111eb;
	return z ^ (z >> 31);
}
/* ---- verbatim from xoshiro256starstar.c ---- */
static inline uint64_t rotl(const uint64_t x, int k) {
	return (x << k) | (x >> (64 - k));
}
static uint64_t s[4];

uint64_t next(void) {
	const uint64_t result = rotl(s[1] * 5, 7) * 9;

	const uint64_t t = s[1] << 17;

	s[2] ^= s[0];
	s[3] ^= s[1];
	s[1] ^= s[2];
	s[0] ^= s[3];

	s[2] ^= t;

	s[3] = rotl(s[3], 45);

	return result;
}
/* ---- harness: seeding as recommended by the authors, Lemire bounded draw ---- */
static void seed(uint64_t v) { x = v; for (int i = 0; i < 4; i++) s[i] = sm_next(); }
static uint64_t bounded(uint64_t n) {
	uint64_t r = next(); __uint128_t m = (__uint128_t)r * n; uint64_t l = (uint64_t)m;
	if (l < n) { uint64_t t = -n % n; while (l < t) { r = next(); m = (__uint128_t)r * n; l = (uint64_t)m; } }
	return (uint64_t)(m >> 64);
}
int main(void) {
	uint64_t seeds[] = { 0, 1, 0x0123456789ABCDEFull };
	for (int k = 0; k < 3; k++) {
		seed(seeds[k]);
		printf("seed 0x%016" PRIX64 " state", seeds[k]);
		for (int i = 0; i < 4; i++) printf(" 0x%016" PRIX64, s[i]);
		printf("\n  next");
		for (int i = 0; i < 6; i++) printf(" 0x%016" PRIX64, next());
		printf("\n");
	}
	seed(42);
	uint64_t bounds[] = { 1, 2, 3, 7, 10, 10000, 1000003, 0x8000000000000001ull, 0xFFFFFFFFFFFFFFFFull, 6 };
	printf("bounded seed 42:");
	for (int i = 0; i < 10; i++) printf(" %" PRIu64 "/%" PRIu64, bounded(bounds[i]), bounds[i]);
	printf("\n");
	return 0;
}
