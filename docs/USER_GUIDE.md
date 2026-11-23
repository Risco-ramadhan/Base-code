# Panduan Pengguna (User Guide) — Portal HRIS EnterpriseBase

Panduan operasional lengkap untuk pengguna harian (**HR Admin**, **Finance / Payroll**, **Manager / Approver**, dan **Karyawan / Staff**) menggunakan aplikasi HRIS berbasis web.

---

## 1. Memulai & Navigasi Aplikasi

### Akses Login & Akun Bawaan (Lingkungan Demo/Awal)
Buka aplikasi di browser (`http://localhost:5173`), lalu masuk menggunakan akun sesuai peran Anda:

| Peran (Role) | Email | Password Awal | Hak Akses Utama |
| :--- | :--- | :--- | :--- |
| **Super Administrator** | `admin@materio.local` | `AdminPassword123!` | Akses penuh seluruh modul, Approval final (Step 2), Menu & RBAC Setup |
| **Tenant / Ops Admin** | `manager@materio.local` | `Manager123!` | Operasional HR, Payroll, Talent, & Approver Level 1 |
| **Standard Staff (ESS)** | `staff@materio.local` | `Staff123!` | Absensi GPS, Pengajuan Lembur, Cuti, Pinjaman, Klaim Biaya, Training & Benefits |

> **Tips Navigasi Cepat**:
> - Tekan **`Ctrl + K`** (atau klik *Search pages...* di bagian atas) untuk melompat cepat ke halaman mana saja.
> - Klik ikon **roda gigi biru** di kanan layar untuk membuka **Theme Customizer** (ganti tema *Light/Dark*, warna aksen, atau gaya kartu *Bordered/Shadow*).

---

## 2. Alur Kerja Persetujuan (Approval Workflow)

Hampir seluruh pengajuan transaksi HRIS menggunakan mekanisme persetujuan terstandar:

1. **Draft** — Dokumen baru disimpan dan masih bisa dihapus.
2. **Pending** — Dokumen sudah diajukan (`Submit`) dan sedang menunggu persetujuan berjenjang (misal Step 1 HR/Admin -> Step 2 Executive).
3. **Approved** — Disetujui penuh dan efek otomatis langsung berjalan (saldo cuti terpotong, gaji terkunci, mutasi jabatan aktif, dsb.).
4. **Rejected (Final)** — Ditolak dengan alasan wajib. Dokumen terkunci permanen (*tidak bisa diedit/ajukan ulang*, silakan buat pengajuan baru jika diperlukan).
5. **Void (Final)** — Pembatalan dokumen yang sudah *Approved* dengan alasan wajib (efek otomatis seperti saldo cuti atau pinjaman akan di-rollback secara bersih).

### Menggunakan Approval Center (`/approvals`)
- Buka menu **WORKFLOW & TRANSACTIONS -> Approval Center** untuk melihat seluruh dokumen dari semua modul yang menunggu persetujuan Anda.
- Klik tombol **Approve** atau **Reject**, isi komentar/alasan, lalu klik **Timeline** (`ikon jam`) untuk melihat jejak waktu setiap approver.

---

## 3. Panduan Modul HRIS

### A. HRIS Analytics & BI (`/hris/analytics` — Seksi *OVERVIEW*)
Dashboard eksekutif lintas perusahaan (*Multi-Company*):
- Gunakan dropdown **Scope: All Companies** di kanan atas untuk memfilter metrik per badan hukum (*PT Materio Nusantara* vs *PT Materio Teknologi Indonesia*) atau gabungan seluruh grup.
- Pantau 6 kartu KPI utama: **Active Headcount**, **Fixed Payroll Base**, **PPh 21 TER Terbaru**, **Biaya Benefits/bulan**, **Rata-rata Skor KPI**, serta **Kontrak/Dokumen Akan Expired**.
- Klik baris pada panel **Operations, Finance & Compliance Pulse** untuk melompat langsung ke modul terkait (misal klik kontrak expired untuk membuka Document Vault).

---

### B. HRIS Core (`/hris/organization`, `/jobs`, `/employees`, `/movements`)
1. **Organization**: Kelola struktur **Company -> Legal Entity -> Business Unit -> Division -> Department -> Section**, **Cost Center**, dan **Work Location** (lengkap dengan koordinat Latitude/Longitude & radius GPS geofencing untuk absensi).
2. **Jobs & Positions**: Atur **Job Family**, **Salary Grade & Step** (min–max rentang gaji), serta **Position** per perusahaan.
3. **Employees (`/hris/employees`)**:
   - Klik **Onboard Employee** untuk menambah karyawan baru beserta penugasan perusahaan, departemen, jabatan, dan status kerja.
   - Klik nama karyawan untuk membuka **Employee 360 Profile** yang memuat tab: Data Pribadi & **Status PTKP / NPWP / BPJS**, Kontak Darurat, **Tanggungan Keluarga**, Riwayat Pendidikan, Pengalaman Kerja, serta Penugasan Kerja.
4. **Career Movements (`/hris/movements`)**:
   - Ajukan **Promotion, Mutation, Company Transfer, Demotion**, atau **Contract Renewal**.
   - Setelah berstatus **Approved**, data Perusahaan, Departemen, Jabatan, dan Masa Kontrak karyawan otomatis diperbarui tanpa perlu edit manual.

---

### C. Time & Leave (`/hris/time-setup`, `/attendance`, `/overtime`, `/leave`)
1. **Time & Leave Setup**: Kelola **Shift Kerja** (jam masuk/keluar & toleransi keterlambatan), **Kalender Hari Libur Nasional**, dan **Jenis & Kebijakan Cuti**.
2. **Attendance & Clock-In (`/hris/attendance`)**:
   - Karyawan menekan **Clock In** atau **Clock Out** pada kartu **My Live ESS Attendance** (sistem otomatis mengecek radius GPS kantor / WFH).
   - Jika lupa absen, buka tab **Attendance Corrections** untuk mengajukan koreksi jam masuk/keluar dengan persetujuan atasan/HR.
3. **Overtime Requests (`/hris/overtime`)**:
   - Ajukan lembur (*Workday / Weekend / Holiday*). Setelah **Approved**, jam lembur otomatis ditambahkan ke rekap absensi harian dan siap ditarik ke Payroll.
4. **Leave Management (`/hris/leave`)**:
   - Pantau kartu **Saldo Cuti** (*Entitlement, Carry Forward, Pending Reserved, Taken, Available*) dan riwayat mutasinya melalui tombol **Ledger**.
   - Saat cuti **Submitted**, saldo langsung di-reserve agar tidak double-booking; jika **Rejected** atau **Void**, saldo otomatis dikembalikan.

---

### D. Payroll & Finance (`/hris/payroll-setup`, `/payroll-runs`, `/loans-expenses`, `/benefits`)
1. **Payroll & Tax Setup (`/hris/payroll-setup`)**:
   - Tab **Employee Compensations**: Atur Gaji Pokok & tunjangan tetap per karyawan (*Set Salary*).
   - Tab **BPJS Config**: Tinjau tarif & batas upah BPJS Kesehatan (`4%/1%`, cap Rp 12 jt) dan BPJS TK (`JKK, JKM, JHT, JP` cap Rp 10,5474 jt).
   - Tab **Payroll Periods**: Buat periode penggajian bulanan baru (*New Period*).
2. **Payroll Runs & Itemized Payslips (`/hris/payroll-runs`)**:
   - Klik **Generate Payroll Batch**, pilih Perusahaan dan Periode. Sistem otomatis menghitung:
     - Gaji Pokok + Tunjangan Tetap
     - Upah Lembur PP 35/2021 (jam lembur belum terkunci)
     - Klaim Biaya Approved yang belum dibayar (*Non-Taxable*)
     - Potongan Cicilan Pinjaman Aktif
     - BPJS Kesehatan & BPJS Ketenagakerjaan (Karyawan & Perusahaan)
     - **PPh 21 TER (PP 58/2023 Kategori A/B/C)** sesuai status PTKP karyawan
   - Klik **Slips** untuk melihat rincian per komponen setiap karyawan. Di dalam modal, klik **Print / PDF Slip** untuk mencetak/menyimpan slip gaji resmi PDF, atau klik **Bank CSV** untuk mengunduh file transfer massal bank (`BankTransfer_*.csv`).
   - Setelah batch disetujui (**Approved**), absensi periode tersebut terkunci, klaim biaya ditandai sudah dibayar, saldo pinjaman berkurang, dan periode ditutup.
3. **Loans & Expenses (`/hris/loans-expenses`)**:
   - **Tab Employee Loans**: Ajukan kasbon/pinjaman karyawan dengan tenor 1–60 bulan dan pantau sisa cicilan.
   - **Tab Travel & Expense Claims**: Ajukan reimbursement perjalanan dinas/biaya operasional (validasi batas plafon per kategori).
4. **Benefits Enrollment (`/hris/benefits`)**:
   - Daftarkan karyawan ke paket **Asuransi Kesehatan Swasta**, **Kacamata & Gigi**, atau **Wellness Stipend** beserta jumlah tanggungan dan lihat porsi biaya Perusahaan vs Karyawan.

---

### E. Talent & Growth (`/hris/recruitment`, `/performance`, `/training`, `/documents`)
1. **Recruitment & ATS (`/hris/recruitment`)**:
   - Buat permintaan lowongan (**Job Vacancies**) dan ajukan persetujuan. Setelah berstatus **Open**, tambahkan kandidat ke **Candidate Pipeline**.
   - Pindahkan tahap kandidat (*Applied -> Screening -> Interview -> Offering*) lewat tombol **Stage**.
   - Klik tombol hijau **Hire** pada kandidat terpilih untuk langsung mengonversinya menjadi **Karyawan Aktif** (otomatis membuat Profil Karyawan, Employment, dan Gaji Awal!).
2. **Performance & KPI (`/hris/performance`)**:
   - Buat evaluasi karyawan per siklus dengan beberapa sasaran KPI (sistem memvalidasi total bobot wajib tepat **100%**).
   - Skor akhir (`0–100`) dan Grade (`A - Exceptional` s/d `E`) dihitung otomatis. Klik **KPIs** untuk melihat kartu skor rinci sebelum mengirim untuk kalibrasi 2-level.
3. **Training & LMS (`/hris/training`)**:
   - Daftarkan karyawan ke sesi pelatihan yang tersedia (**Enroll Employee**).
   - Setelah disetujui dan pelatihan selesai, klik **Certify** untuk mencatat nilai asesmen dan menerbitkan Nomor Sertifikat.
4. **Document Vault (`/hris/documents`)**:
   - Simpan nomor dan masa berlaku kontrak **PKWT/PKWTT**, **e-KTP**, **Sertifikat**, dan **Ijazah**.
   - Klik KPI **Expiring ≤ 60 Days** atau **Expired** untuk menyaring dokumen kontrak/sertifikat yang perlu segera diperpanjang, lalu gunakan ikon perisai untuk verifikasi HR.

---

## 4. Administrasi Sistem (Untuk SuperAdmin / IT)

- **Users & Roles (`/users`, `/roles`)**: Tambah pengguna, assign multi-role, dan atur centang matriks hak akses (Permission Matrix) maupun visibilitas menu per role.
- **Menu Management (`/menus`)**: Ubah judul, ikon, badge, urutan sidebar, atau klik ikon **Approval Rules** pada suatu menu untuk menambah/mengurangi jenjang approval (misalnya ubah Cuti dari 2-step menjadi 1-step atau auto-approve).
- **Audit Trail (`/audit-logs`)**: Lacak siapa mengubah data apa, kapan, dan bandingkan nilai **Before vs After** dalam format JSON diff.
