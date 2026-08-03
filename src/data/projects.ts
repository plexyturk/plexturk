import type { Project } from '@/lib/types';

/**
 * Altı kurgusal portfolyo projesi. Sıra, salondaki yerleşim sırasıdır:
 * 0-2 sol duvar (girişten dibe), 3-5 sağ duvar.
 */
export const PROJECTS: Project[] = [
  {
    id: 'aviation',
    title: 'Cinematic Aviation Portfolio',
    category: 'Creative Development',
    tech: ['Next.js', 'Three.js', 'GSAP'],
    role: 'Lead Creative Developer',
    year: '2024',
    description:
      'Bir uçuş fotoğrafçısının arşivi için tasarlanmış, kaydırmaya bağlı sinematik bir anlatı. Scroll konumu tek bir GSAP zaman çizelgesini sürüyor; kamera, ışık ve tipografi aynı eğriyi paylaşıyor. Görseller yatay bir mip zincirinden aşamalı yükleniyor, böylece ilk kare 1.2 saniyede geliyor.',
    variant: 0,
    accent: '#e0a86a',
  },
  {
    id: 'ai-workspace',
    title: 'AI Design Workspace',
    category: 'AI Product',
    tech: ['React', 'TypeScript', 'AI APIs'],
    role: 'Full-Stack Developer',
    year: '2025',
    description:
      'Tasarım ekiplerinin brief yazıp varyant üretebildiği ortak bir çalışma yüzeyi. Model çağrıları akış hâlinde geliyor ve kısmi sonuçlar tuvale anında düşüyor. Sürüm geçmişi değişmez bir kayıt olarak tutuluyor; her varyant kendisini üreten istemle birlikte saklanıyor.',
    variant: 1,
    accent: '#7fa9c9',
  },
  {
    id: 'fashion',
    title: 'Interactive Fashion Experience',
    category: 'E-Commerce',
    tech: ['Next.js', 'WebGL', 'Headless CMS'],
    role: 'Frontend Engineer',
    year: '2024',
    description:
      'Bir kapsül koleksiyon lansmanı için ürün sayfasının yerini alan kumaş simülasyonlu bir vitrin. Kumaş hareketi hafif bir vertex shader ile yapılıyor, fizik çözücü yok. Katalog headless CMS\'ten geliyor ve tüm ürün sayfaları build sırasında statik olarak üretiliyor.',
    variant: 2,
    accent: '#c98b8b',
  },
  {
    id: 'architecture',
    title: 'Immersive Architecture Studio',
    category: '3D Website',
    tech: ['React Three Fiber', 'Blender', 'GSAP'],
    role: 'Creative Developer',
    year: '2023',
    description:
      'Bir mimarlık ofisinin üç yapısını gezilebilir kesitler hâlinde sunan tanıtım sitesi. Modeller Blender\'da düşük poligonlu üretilip pişirilmiş ışık dokularıyla geliyor; sahnede tek bir gerçek zamanlı ışık var. Kesit geçişleri kamera hedefini değil, kırpma düzlemini hareket ettiriyor.',
    variant: 3,
    accent: '#9ab08f',
  },
  {
    id: 'analytics',
    title: 'Intelligent Analytics Platform',
    category: 'SaaS Dashboard',
    tech: ['React', 'TypeScript', 'Data Visualization'],
    role: 'Senior Frontend Engineer',
    year: '2025',
    description:
      'Operasyon ekipleri için gerçek zamanlı metrik panosu. Grafik katmanı sanallaştırılmış bir canvas üzerinde çiziliyor; 40 bin noktalı seriler kaydırmada kare düşürmüyor. Eşik alarmları sunucuda değerlendirilip tek bir websocket kanalından toplu hâlde iniyor.',
    variant: 4,
    accent: '#b49ac9',
  },
  {
    id: 'creative-lab',
    title: 'Creative Coding Laboratory',
    category: 'Experimental Web',
    tech: ['Three.js', 'GLSL', 'Web Audio'],
    role: 'Independent Developer',
    year: '2024',
    description:
      'Ses ile görüntüyü aynı zaman tabanında birleştiren açık uçlu bir deney koleksiyonu. Her parça bir fragment shader ve Web Audio analiz düğümünden ibaret; frekans bandı doğrudan uniform olarak geçiyor. Parçalar tek bir çalıştırma döngüsünü paylaşıyor, sekme arkaplandayken döngü duruyor.',
    variant: 5,
    accent: '#d0a3c8',
  },
];

export const CONTACT = {
  name: 'Yıldız Dikme',
  roles: ['Full-Stack Developer', 'Creative Developer', 'Technology Content Creator'],
  skills: [
    'React',
    'Next.js',
    'TypeScript',
    'Three.js',
    'React Three Fiber',
    'AI-assisted development',
  ],
  links: [
    { label: 'YouTube', href: '#youtube' },
    { label: 'GitHub', href: '#github' },
    { label: 'LinkedIn', href: '#linkedin' },
    { label: 'E-posta', href: '#email' },
  ],
} as const;
