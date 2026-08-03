/** @type {import('next').NextConfig} */
const nextConfig = {
  reactStrictMode: true,
  // three ve r3f ekosistemi ESM; Next'in transpile etmesi gerekiyor
  transpilePackages: ['three'],
};

export default nextConfig;
