'use client';

import { motion } from 'framer-motion';

export default function LoadingScreen({ label = 'Galeri hazırlanıyor' }: { label?: string }) {
  return (
    <motion.div
      className="warm-wash fixed inset-0 z-[60] flex flex-col items-center justify-center"
      initial={{ opacity: 1 }}
      exit={{ opacity: 0 }}
      transition={{ duration: 0.5, ease: [0.22, 1, 0.36, 1] }}
      data-testid="loading-screen"
    >
      <p className="text-[10px] uppercase tracking-[0.34em] text-warm/70">
        The Interactive Project Museum
      </p>
      <h1 className="mt-5 font-display text-3xl text-bone/90 sm:text-4xl">{label}</h1>

      <div className="mt-8 h-px w-40 overflow-hidden bg-white/10">
        <motion.div
          className="h-full w-1/3 bg-warm/80"
          animate={{ x: ['-100%', '300%'] }}
          transition={{ duration: 1.4, repeat: Infinity, ease: 'easeInOut' }}
        />
      </div>
    </motion.div>
  );
}
