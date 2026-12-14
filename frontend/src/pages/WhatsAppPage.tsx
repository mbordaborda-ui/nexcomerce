import { useEffect, useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  Bot,
  CheckCheck,
  ChevronLeft,
  CircleAlert,
  CircleCheck,
  CircleHelp,
  Download,
  ExternalLink,
  FileText,
  Handshake,
  Headphones,
  KeyRound,
  MessageCircle,
  Pencil,
  Phone,
  Plug,
  Plus,
  RefreshCw,
  Send,
  ShieldCheck,
  Sparkles,
  TestTube2,
  Trash2,
  Upload,
  UserCheck,
  UtensilsCrossed,
  Webhook,
  Zap,
} from 'lucide-react'
import { api, ApiError } from '../lib/api'
import { useAuth, usePermissions } from '../lib/auth'
import type {
  BotReply,
  Conversation,
  ConversationDetail,
  FAQ,
  MenuCategory,
  MenuItem,
  Message,
  MetaActionResult,
  MetaTestResult,
  TestAiResult,
  WhatsAppAccount,
  WhatsAppDiagnostics,
  WhatsAppMenu,
  WhatsAppStats,
  WebhookInfo,
} from '../lib/types'
import { conversationStatusLabels, intentLabels, money, timeOnly } from '../lib/format'
import {
  Avatar,
  Badge,
  Button,
  ConfirmDialog,
  CopyButton,
  EmptyState,
  Field,
  Input,
  Modal,
  PageHeader,
  PageLoader,
  SearchInput,
  Select,
  Tabs,
  Textarea,
  Toggle,
  cn,
  useToast,
} from '../components/ui'

type AccountForm = {
  wabaId: string
  phoneNumberId: string
  displayPhoneNumber: string
  accessToken: string
  appSecret: string
  isEnabled: boolean
  aiEnabled: boolean
  aiModel: string
  welcomeMessage: string
  fallbackMessage: string
  handoffMessage: string
  businessHoursText: string
  locationText: string
  paymentMethodsText: string
  servicesText: string
  systemPrompt: string
  autoReplyEnabled: boolean
  productLookupEnabled: boolean
  aiApiKey: string
  clearAiApiKey: boolean
  aiProvider: string
  aiBaseUrl: string
  aiTemperature: string
  aiMaxTokens: string
  aiLanguage: string
  aiTone: string
  aiFallbackToHuman: boolean
  respect24HourWindow: boolean
  automatedRepliesPerHour: string
  optOutKeywords: string
  handoffKeywords: string
  optOutMessage: string
}

const emptyAccount: AccountForm = {
  wabaId: '', phoneNumberId: '', displayPhoneNumber: '', accessToken: '', appSecret: '', isEnabled: false,
  aiEnabled: true, aiModel: 'gpt-4o-mini',
  welcomeMessage: '¡Hola! 👋 Gracias por escribirnos. ¿En qué podemos ayudarte?',
  fallbackMessage: 'No entendí tu mensaje. Un asesor te ayudará en un momento.',
  handoffMessage: 'Te estamos conectando con un asesor humano. Por favor espera un momento.',
  businessHoursText: '', locationText: '', paymentMethodsText: '', servicesText: '', systemPrompt: '',
  autoReplyEnabled: true, productLookupEnabled: true,
  aiApiKey: '', clearAiApiKey: false, aiProvider: 'openai', aiBaseUrl: '',
  aiTemperature: '0.3', aiMaxTokens: '350', aiLanguage: 'es', aiTone: '',
  aiFallbackToHuman: true, respect24HourWindow: true, automatedRepliesPerHour: '25',
  optOutKeywords: 'baja,stop,no molestar,cancelar,no escribir,no gracias',
  handoffKeywords: 'asesor,humano,persona real,agente,vendedor,hablar con alguien,atencion al cliente',
  optOutMessage: 'Listo, no enviaremos más mensajes automáticos. Si necesitas algo, escríbenos y con gusto te ayudamos. 💜',
}

type FaqForm = { question: string; answer: string; keywords: string; priority: string; isActive: boolean }
const emptyFaq: FaqForm = { question: '', answer: '', keywords: '', priority: '0', isActive: true }

export function WhatsAppPage() {
  const { session } = useAuth()
  const { canManageWhatsApp } = usePermissions()
  const toast = useToast()
  const queryClient = useQueryClient()
  const symbol = session?.tenant.currencySymbol ?? '$'

  const [tab, setTab] = useState<'inbox' | 'automation' | 'menu' | 'settings'>('inbox')
  const [statusFilter, setStatusFilter] = useState('')
  const [search, setSearch] = useState('')
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [draft, setDraft] = useState('')
  const [faqOpen, setFaqOpen] = useState(false)
  const [editingFaq, setEditingFaq] = useState<FAQ | null>(null)
  const [faqForm, setFaqForm] = useState<FaqForm>(emptyFaq)
  const [deletingFaq, setDeletingFaq] = useState<FAQ | null>(null)
  const [accountForm, setAccountForm] = useState<AccountForm>(emptyAccount)
  const [simInput, setSimInput] = useState('')
  const [simReply, setSimReply] = useState<BotReply | null>(null)
  const [testTo, setTestTo] = useState('')
  const [testMessage, setTestMessage] = useState('')
  const [aiPrompt, setAiPrompt] = useState('')
  const [aiTest, setAiTest] = useState<TestAiResult | null>(null)
  const [metaTest, setMetaTest] = useState<MetaTestResult | null>(null)

  // ── Menú ───────────────────────────────────────────────────────────────
  const [catOpen, setCatOpen] = useState(false)
  const [editingCat, setEditingCat] = useState<MenuCategory | null>(null)
  const [catForm, setCatForm] = useState({ name: '', description: '', position: '0', isActive: true })
  const [deletingCat, setDeletingCat] = useState<MenuCategory | null>(null)
  const [itemOpen, setItemOpen] = useState(false)
  const [editingItem, setEditingItem] = useState<MenuItem | null>(null)
  const [itemForm, setItemForm] = useState({ categoryId: '', name: '', description: '', price: '', tags: '', position: '0', isAvailable: true })
  const [deletingItem, setDeletingItem] = useState<MenuItem | null>(null)
  const [menuForm, setMenuForm] = useState({ menuEnabled: true, sendMenuPdf: false, menuPdfCaption: '' })
  const [pdfUrl, setPdfUrl] = useState('')

  const scrollRef = useRef<HTMLDivElement | null>(null)
  const fileInputRef = useRef<HTMLInputElement | null>(null)

  const { data: stats } = useQuery({
    queryKey: ['whatsapp-stats'],
    queryFn: () => api.get<WhatsAppStats>('/whatsapp/stats', { days: 14 }),
    refetchInterval: 60000,
  })

  const { data: conversations, isLoading: conversationsLoading } = useQuery({
    queryKey: ['whatsapp-conversations', statusFilter, search],
    queryFn: () => api.get<Conversation[]>('/whatsapp/conversations', { status: statusFilter || undefined, search }),
    refetchInterval: 20000,
  })

  const { data: detail, isLoading: detailLoading } = useQuery({
    queryKey: ['whatsapp-conversation', selectedId],
    queryFn: () => api.get<ConversationDetail>(`/whatsapp/conversations/${selectedId}`),
    enabled: Boolean(selectedId),
    refetchInterval: 15000,
  })

  const { data: account } = useQuery({ queryKey: ['whatsapp-account'], queryFn: () => api.get<WhatsAppAccount>('/whatsapp/account') })
  const { data: webhook } = useQuery({ queryKey: ['whatsapp-webhook'], queryFn: () => api.get<WebhookInfo>('/whatsapp/webhook-info') })
  const { data: diagnostics } = useQuery({ queryKey: ['whatsapp-diagnostics'], queryFn: () => api.get<WhatsAppDiagnostics>('/whatsapp/account/diagnostics') })
  const { data: faqs, isLoading: faqsLoading } = useQuery({ queryKey: ['whatsapp-faqs'], queryFn: () => api.get<FAQ[]>('/whatsapp/faqs') })
  const { data: menu, isLoading: menuLoading } = useQuery({ queryKey: ['whatsapp-menu'], queryFn: () => api.get<WhatsAppMenu>('/whatsapp/menu') })

  useEffect(() => {
    if (!menu) return
    setMenuForm({
      menuEnabled: menu.menuEnabled,
      sendMenuPdf: menu.sendMenuPdf,
      menuPdfCaption: menu.menuPdfCaption ?? '',
    })
    setPdfUrl(menu.pdfMode === 'url' ? menu.pdfUrl ?? '' : '')
  }, [menu])

  useEffect(() => {
    if (!account) return
    setAccountForm({
      wabaId: account.wabaId ?? '',
      phoneNumberId: account.phoneNumberId ?? '',
      displayPhoneNumber: account.displayPhoneNumber ?? '',
      accessToken: '',
      appSecret: '',
      isEnabled: account.isEnabled,
      aiEnabled: account.aiEnabled,
      aiModel: account.aiModel ?? 'gpt-4o-mini',
      welcomeMessage: account.welcomeMessage,
      fallbackMessage: account.fallbackMessage,
      handoffMessage: account.handoffMessage,
      businessHoursText: account.businessHoursText ?? '',
      locationText: account.locationText ?? '',
      paymentMethodsText: account.paymentMethodsText ?? '',
      servicesText: account.servicesText ?? '',
      systemPrompt: account.systemPrompt ?? '',
      autoReplyEnabled: account.autoReplyEnabled,
      productLookupEnabled: account.productLookupEnabled,
      aiApiKey: '',
      clearAiApiKey: false,
      aiProvider: account.aiProvider ?? 'openai',
      aiBaseUrl: account.aiBaseUrl ?? '',
      aiTemperature: String(account.aiTemperature ?? 0.3),
      aiMaxTokens: String(account.aiMaxTokens || 350),
      aiLanguage: account.aiLanguage ?? 'es',
      aiTone: account.aiTone ?? '',
      aiFallbackToHuman: account.aiFallbackToHuman,
      respect24HourWindow: account.respect24HourWindow,
      automatedRepliesPerHour: String(account.automatedRepliesPerHour ?? 25),
      optOutKeywords: account.optOutKeywords ?? '',
      handoffKeywords: account.handoffKeywords ?? '',
      optOutMessage: account.optOutMessage ?? '',
    })
  }, [account])

  useEffect(() => {
    if (!scrollRef.current) return
    scrollRef.current.scrollTop = scrollRef.current.scrollHeight
  }, [detail?.messages.length, selectedId])

  const sendMutation = useMutation({
    mutationFn: () => api.post<{ message: Message; simulated: boolean; warning?: string | null }>(`/whatsapp/conversations/${selectedId}/messages`, { body: draft }),
    onSuccess: (result) => {
      setDraft('')
      if (result.warning) toast(result.warning, 'info')
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-conversation', selectedId] })
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-conversations'] })
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-stats'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo enviar el mensaje.', 'error'),
  })

  const handoffMutation = useMutation({
    mutationFn: () => api.post<Conversation>(`/whatsapp/conversations/${selectedId}/handoff`, { userId: null }),
    onSuccess: () => {
      toast('Conversación asignada a un asesor.')
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-conversation', selectedId] })
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-conversations'] })
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-stats'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo asignar la conversación.', 'error'),
  })

  const statusMutation = useMutation({
    mutationFn: (action: 'close' | 'reopen') => api.post<Conversation>(`/whatsapp/conversations/${selectedId}/${action}`),
    onSuccess: (_, action) => {
      toast(action === 'close' ? 'Conversación cerrada.' : 'Conversación reabierta y devuelta al bot.')
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-conversation', selectedId] })
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-conversations'] })
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-stats'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo actualizar la conversación.', 'error'),
  })

  const saveAccount = useMutation({
    mutationFn: () =>
      api.put<WhatsAppAccount>('/whatsapp/account', {
        wabaId: accountForm.wabaId || null,
        phoneNumberId: accountForm.phoneNumberId || null,
        displayPhoneNumber: accountForm.displayPhoneNumber || null,
        accessToken: accountForm.accessToken || null,
        appSecret: accountForm.appSecret || null,
        isEnabled: accountForm.isEnabled,
        aiEnabled: accountForm.aiEnabled,
        aiModel: accountForm.aiModel || null,
        welcomeMessage: accountForm.welcomeMessage,
        fallbackMessage: accountForm.fallbackMessage,
        handoffMessage: accountForm.handoffMessage,
        businessHoursText: accountForm.businessHoursText || null,
        locationText: accountForm.locationText || null,
        paymentMethodsText: accountForm.paymentMethodsText || null,
        servicesText: accountForm.servicesText || null,
        systemPrompt: accountForm.systemPrompt || null,
        autoReplyEnabled: accountForm.autoReplyEnabled,
        productLookupEnabled: accountForm.productLookupEnabled,
        aiApiKey: accountForm.aiApiKey || null,
        clearAiApiKey: accountForm.clearAiApiKey,
        aiProvider: accountForm.aiProvider || null,
        aiBaseUrl: accountForm.aiBaseUrl || null,
        aiTemperature: Number(accountForm.aiTemperature) || 0,
        aiMaxTokens: Number(accountForm.aiMaxTokens) || 350,
        aiLanguage: accountForm.aiLanguage || null,
        aiTone: accountForm.aiTone || null,
        aiFallbackToHuman: accountForm.aiFallbackToHuman,
        respect24HourWindow: accountForm.respect24HourWindow,
        automatedRepliesPerHour: Number(accountForm.automatedRepliesPerHour) || 0,
        optOutKeywords: accountForm.optOutKeywords || null,
        handoffKeywords: accountForm.handoffKeywords || null,
        optOutMessage: accountForm.optOutMessage || null,
      }),
    onSuccess: () => {
      toast('Configuración de WhatsApp guardada.')
      setAccountForm((current) => ({ ...current, accessToken: '', appSecret: '', aiApiKey: '', clearAiApiKey: false }))
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-account'] })
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-webhook'] })
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-diagnostics'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo guardar la configuración.', 'error'),
  })

  const generateToken = useMutation({
    mutationFn: () => api.post<WhatsAppAccount>('/whatsapp/account/generate-verify-token'),
    onSuccess: () => {
      toast('Nuevo token de verificación generado.')
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-account'] })
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-webhook'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo generar el token.', 'error'),
  })

  const simulate = useMutation({
    mutationFn: () => api.post<BotReply>('/whatsapp/simulate', { message: simInput }),
    onSuccess: (reply) => setSimReply(reply),
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo probar el bot.', 'error'),
  })

  const testAi = useMutation({
    mutationFn: () => api.post<TestAiResult>('/whatsapp/account/test-ai', { message: aiPrompt || null }),
    onSuccess: (result) => {
      setAiTest(result)
      toast(result.ok ? 'La IA respondió correctamente.' : 'La IA no respondió. Revisa la configuración.', result.ok ? 'success' : 'error')
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-diagnostics'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo probar la IA.', 'error'),
  })

  const testMeta = useMutation({
    mutationFn: () =>
      api.post<MetaTestResult>('/whatsapp/account/test-meta', {
        phoneNumberId: accountForm.phoneNumberId || null,
        accessToken: accountForm.accessToken || null,
        wabaId: accountForm.wabaId || null,
      }),
    onSuccess: (result) => {
      setMetaTest(result)
      toast(result.ok ? 'Conexión con Meta verificada.' : 'Meta rechazó la conexión. Revisa el detalle.', result.ok ? 'success' : 'error')
      if (result.ok) {
        if (result.displayPhoneNumber) {
          setAccountForm((current) => ({ ...current, displayPhoneNumber: current.displayPhoneNumber || result.displayPhoneNumber! }))
        }
        void queryClient.invalidateQueries({ queryKey: ['whatsapp-webhook'] })
        void queryClient.invalidateQueries({ queryKey: ['whatsapp-diagnostics'] })
      }
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo probar la conexión con Meta.', 'error'),
  })

  const subscribeWebhook = useMutation({
    mutationFn: () =>
      api.post<MetaActionResult>('/whatsapp/account/subscribe-webhook', {
        wabaId: accountForm.wabaId || null,
        accessToken: accountForm.accessToken || null,
      }),
    onSuccess: (result) => {
      toast(result.ok ? 'Webhook suscrito a tu cuenta de WhatsApp Business.' : result.error ?? 'No se pudo suscribir el webhook.', result.ok ? 'success' : 'error')
      if (result.ok) testMeta.mutate()
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo suscribir el webhook.', 'error'),
  })

  const testSend = useMutation({
    mutationFn: () => api.post<{ sent: boolean; simulated: boolean; message: string }>('/whatsapp/test-send', { to: testTo, message: testMessage }),
    onSuccess: (result) => toast(result.message, result.sent ? 'success' : 'info'),
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo enviar la prueba.', 'error'),
  })

  const openFaq = (faq?: FAQ) => {
    setEditingFaq(faq ?? null)
    setFaqForm(faq ? { question: faq.question, answer: faq.answer, keywords: faq.keywords ?? '', priority: String(faq.priority), isActive: faq.isActive } : emptyFaq)
    setFaqOpen(true)
  }

  const saveFaq = useMutation({
    mutationFn: () => {
      const payload = {
        question: faqForm.question,
        answer: faqForm.answer,
        keywords: faqForm.keywords || null,
        priority: Number(faqForm.priority) || 0,
        isActive: faqForm.isActive,
      }
      return editingFaq ? api.put<FAQ>(`/whatsapp/faqs/${editingFaq.id}`, payload) : api.post<FAQ>('/whatsapp/faqs', payload)
    },
    onSuccess: () => {
      toast(editingFaq ? 'Pregunta actualizada.' : 'Pregunta agregada.')
      setFaqOpen(false)
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-faqs'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo guardar la pregunta.', 'error'),
  })

  const deleteFaq = useMutation({
    mutationFn: (id: string) => api.delete(`/whatsapp/faqs/${id}`),
    onSuccess: () => {
      toast('Pregunta eliminada.')
      setDeletingFaq(null)
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-faqs'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo eliminar la pregunta.', 'error'),
  })

  const readFileAsBase64 = (file: File) =>
    new Promise<string>((resolve, reject) => {
      const reader = new FileReader()
      reader.onload = () => {
        const result = typeof reader.result === 'string' ? reader.result : ''
        resolve(result.includes(',') ? result.slice(result.indexOf(',') + 1) : result)
      }
      reader.onerror = () => reject(new Error('No se pudo leer el archivo.'))
      reader.readAsDataURL(file)
    })

  const saveMenuSettings = useMutation({
    mutationFn: () => api.put<WhatsAppMenu>('/whatsapp/menu/settings', menuForm),
    onSuccess: () => {
      toast('Ajustes del menú guardados.')
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-menu'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudieron guardar los ajustes.', 'error'),
  })

  const uploadMenuPdf = useMutation({
    mutationFn: async (file: File) => {
      if (!file.name.toLowerCase().endsWith('.pdf') && file.type !== 'application/pdf') {
        throw new ApiError('Selecciona un archivo PDF.', 400)
      }
      if (file.size > 5 * 1024 * 1024) throw new ApiError('El PDF no puede superar 5 MB.', 400)
      const contentBase64 = await readFileAsBase64(file)
      return api.post<WhatsAppMenu>('/whatsapp/menu/pdf', { fileName: file.name, contentBase64 })
    },
    onSuccess: () => {
      toast('PDF del menú actualizado.')
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-menu'] })
    },
    onError: (error) => toast(error instanceof Error ? error.message : 'No se pudo subir el PDF.', 'error'),
  })

  const saveMenuPdfUrl = useMutation({
    mutationFn: () => api.put<WhatsAppMenu>('/whatsapp/menu/pdf-url', { url: pdfUrl }),
    onSuccess: () => {
      toast('Enlace del menú guardado.')
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-menu'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo guardar el enlace.', 'error'),
  })

  const deleteMenuPdf = useMutation({
    mutationFn: () => api.delete<WhatsAppMenu>('/whatsapp/menu/pdf'),
    onSuccess: () => {
      toast('PDF del menú eliminado.')
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-menu'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo quitar el PDF.', 'error'),
  })

  const openCategory = (category?: MenuCategory) => {
    setEditingCat(category ?? null)
    setCatForm(category
      ? { name: category.name, description: category.description ?? '', position: String(category.position), isActive: category.isActive }
      : { name: '', description: '', position: '0', isActive: true })
    setCatOpen(true)
  }

  const saveCategory = useMutation({
    mutationFn: () => {
      const payload = {
        name: catForm.name,
        description: catForm.description || null,
        position: Number(catForm.position) || 0,
        isActive: catForm.isActive,
      }
      return editingCat
        ? api.put<MenuCategory>(`/whatsapp/menu/categories/${editingCat.id}`, payload)
        : api.post<MenuCategory>('/whatsapp/menu/categories', payload)
    },
    onSuccess: () => {
      toast(editingCat ? 'Categoría actualizada.' : 'Categoría agregada.')
      setCatOpen(false)
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-menu'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo guardar la categoría.', 'error'),
  })

  const deleteCategory = useMutation({
    mutationFn: (id: string) => api.delete(`/whatsapp/menu/categories/${id}`),
    onSuccess: () => {
      toast('Categoría eliminada.')
      setDeletingCat(null)
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-menu'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo eliminar la categoría.', 'error'),
  })

  const openItem = (categoryId: string, item?: MenuItem) => {
    setEditingItem(item ?? null)
    setItemForm(item
      ? { categoryId: item.categoryId, name: item.name, description: item.description ?? '', price: String(item.price), tags: item.tags ?? '', position: String(item.position), isAvailable: item.isAvailable }
      : { categoryId, name: '', description: '', price: '', tags: '', position: '0', isAvailable: true })
    setItemOpen(true)
  }

  const saveItem = useMutation({
    mutationFn: () => {
      const payload = {
        categoryId: itemForm.categoryId,
        name: itemForm.name,
        description: itemForm.description || null,
        price: Number(itemForm.price) || 0,
        isAvailable: itemForm.isAvailable,
        position: Number(itemForm.position) || 0,
        tags: itemForm.tags || null,
      }
      return editingItem
        ? api.put<MenuItem>(`/whatsapp/menu/items/${editingItem.id}`, payload)
        : api.post<MenuItem>('/whatsapp/menu/items', payload)
    },
    onSuccess: () => {
      toast(editingItem ? 'Ítem actualizado.' : 'Ítem agregado.')
      setItemOpen(false)
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-menu'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo guardar el ítem.', 'error'),
  })

  const deleteItem = useMutation({
    mutationFn: (id: string) => api.delete(`/whatsapp/menu/items/${id}`),
    onSuccess: () => {
      toast('Ítem eliminado.')
      setDeletingItem(null)
      void queryClient.invalidateQueries({ queryKey: ['whatsapp-menu'] })
    },
    onError: (error) => toast(error instanceof ApiError ? error.message : 'No se pudo eliminar el ítem.', 'error'),
  })

  const selectedConversation = detail?.conversation
  const conversationsList = conversations ?? []

  if (!canManageWhatsApp && session?.user.role !== 'Owner' && session?.user.role !== 'Admin') {
    return (
      <div className="page">
        <EmptyState title="No tienes acceso a WhatsApp" description="Solicita a un administrador el permiso para gestionar conversaciones y automatizaciones." icon={<MessageCircle className="size-5" />} />
      </div>
    )
  }

  return (
    <div className="page">
      <PageHeader
        title="WhatsApp Business"
        subtitle="Atención automática con IA, preguntas frecuentes y handoff humano."
        actions={
          <div className="flex items-center gap-2">
            <Badge tone={account?.isEnabled ? 'green' : 'amber'}>
              <span className={cn('size-1.5 rounded-full', account?.isEnabled ? 'bg-emerald-500' : 'bg-amber-500')} />
              {account?.isEnabled ? 'Conectado' : 'Modo simulación'}
            </Badge>
            {account?.aiKeyConfigured ? <Badge tone="violet"><Sparkles className="size-3" /> IA activa</Badge> : <Badge tone="gray">IA opcional</Badge>}
          </div>
        }
      />

      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <div className="card p-4">
          <div className="flex items-start justify-between">
            <p className="text-[11px] font-semibold uppercase tracking-wide text-muted">Conversaciones</p>
            <span className="flex size-8 items-center justify-center rounded-lg bg-brand-50 text-brand-600"><MessageCircle className="size-4" /></span>
          </div>
          <p className="mt-2 font-display text-[20px] font-bold text-ink">{stats?.openConversations ?? 0}</p>
          <p className="mt-1 text-[10px] text-muted">{stats?.totalConversations ?? 0} en total</p>
        </div>
        <div className="card p-4">
          <div className="flex items-start justify-between">
            <p className="text-[11px] font-semibold uppercase tracking-wide text-muted">Con asesor</p>
            <span className="flex size-8 items-center justify-center rounded-lg bg-amber-50 text-amber-600"><Headphones className="size-4" /></span>
          </div>
          <p className="mt-2 font-display text-[20px] font-bold text-ink">{stats?.humanConversations ?? 0}</p>
          <p className="mt-1 text-[10px] text-muted">Requieren atención humana</p>
        </div>
        <div className="card p-4">
          <div className="flex items-start justify-between">
            <p className="text-[11px] font-semibold uppercase tracking-wide text-muted">Automatización</p>
            <span className="flex size-8 items-center justify-center rounded-lg bg-emerald-50 text-emerald-600"><Zap className="size-4" /></span>
          </div>
          <p className="mt-2 font-display text-[20px] font-bold text-ink">{stats?.automationRate ?? 0}%</p>
          <p className="mt-1 text-[10px] text-muted">{stats?.automatedMessages ?? 0} respuestas automáticas</p>
        </div>
        <div className="card p-4">
          <div className="flex items-start justify-between">
            <p className="text-[11px] font-semibold uppercase tracking-wide text-muted">Mensajes</p>
            <span className="flex size-8 items-center justify-center rounded-lg bg-sky-50 text-sky-600"><Send className="size-4" /></span>
          </div>
          <p className="mt-2 font-display text-[20px] font-bold text-ink">{(stats?.inboundMessages ?? 0) + (stats?.outboundMessages ?? 0)}</p>
          <p className="mt-1 text-[10px] text-muted">{stats?.activeContacts ?? 0} contactos activos</p>
        </div>
      </div>

      <div className="mt-4">
        <Tabs
          value={tab}
          onChange={setTab}
          tabs={[
            { id: 'inbox', label: 'Bandeja', count: conversationsList.reduce((sum, item) => sum + item.unreadCount, 0) || undefined, icon: <MessageCircle className="size-3.5" /> },
            { id: 'automation', label: 'Automatización', icon: <Bot className="size-3.5" /> },
            { id: 'menu', label: 'Menú', icon: <UtensilsCrossed className="size-3.5" /> },
            { id: 'settings', label: 'Conexión', icon: <Webhook className="size-3.5" /> },
          ]}
        />
      </div>

      {tab === 'inbox' && (
        <div className="card mt-3 overflow-hidden">
          <div className="grid md:grid-cols-[320px_1fr] xl:grid-cols-[360px_1fr]">
            <div className={cn('border-line md:border-r', selectedId && 'hidden md:block')}>
              <div className="space-y-2 border-b border-line p-3">
                <SearchInput value={search} onChange={setSearch} placeholder="Buscar conversación…" />
                <div className="flex gap-1.5">
                  {[
                    { id: '', label: 'Todas' },
                    { id: 'Bot', label: 'Bot' },
                    { id: 'Human', label: 'Asesor' },
                    { id: 'Closed', label: 'Cerradas' },
                  ].map((option) => (
                    <button
                      key={option.id}
                      onClick={() => setStatusFilter(option.id)}
                      className={cn(
                        'flex-1 rounded-lg px-2 py-1.5 text-[10.5px] font-semibold transition-colors',
                        statusFilter === option.id ? 'bg-brand-600 text-white' : 'bg-canvas text-muted hover:bg-brand-50',
                      )}
                    >
                      {option.label}
                    </button>
                  ))}
                </div>
              </div>

              <div className="max-h-[62vh] overflow-y-auto scroll-thin md:max-h-[600px]">
                {conversationsLoading ? (
                  <PageLoader label="Cargando bandeja…" />
                ) : conversationsList.length === 0 ? (
                  <EmptyState title="Sin conversaciones" description="Los mensajes de WhatsApp aparecerán aquí." icon={<MessageCircle className="size-5" />} />
                ) : (
                  conversationsList.map((conversation) => (
                    <button
                      key={conversation.id}
                      onClick={() => setSelectedId(conversation.id)}
                      className={cn(
                        'flex w-full items-start gap-2.5 border-b border-line/70 px-3 py-3 text-left transition-colors hover:bg-brand-50/50',
                        selectedId === conversation.id && 'bg-brand-50/70',
                      )}
                    >
                      <Avatar name={conversation.contactName} src={conversation.avatarUrl} size="sm" />
                      <div className="min-w-0 flex-1">
                        <div className="flex items-center gap-1.5">
                          <p className="min-w-0 flex-1 truncate text-[12px] font-semibold text-ink">{conversation.contactName}</p>
                          <span className="shrink-0 text-[9px] text-muted">{timeOnly(conversation.lastMessageAt)}</span>
                        </div>
                        <p className="mt-0.5 truncate text-[10.5px] text-muted">{conversation.lastMessagePreview ?? 'Sin mensajes'}</p>
                        <div className="mt-1 flex items-center gap-1.5">
                          <Badge tone={conversation.status === 'Human' ? 'amber' : conversation.status === 'Closed' ? 'gray' : 'violet'}>
                            {conversationStatusLabels[conversation.status] ?? conversation.status}
                          </Badge>
                          {conversation.unreadCount > 0 && (
                            <span className="flex size-4 items-center justify-center rounded-full bg-rose-500 text-[8.5px] font-bold text-white">{conversation.unreadCount}</span>
                          )}
                        </div>
                      </div>
                    </button>
                  ))
                )}
              </div>
            </div>

            <div className={cn('flex min-h-[420px] flex-col md:min-h-[600px]', !selectedId && 'hidden md:flex')}>
              {!selectedId ? (
                <div className="flex flex-1 items-center justify-center">
                  <EmptyState title="Elige una conversación" description="Selecciona un chat para ver el historial y responder." icon={<MessageCircle className="size-5" />} />
                </div>
              ) : detailLoading || !detail ? (
                <PageLoader label="Abriendo conversación…" />
              ) : (
                <>
                  <div className="flex flex-wrap items-center gap-2 border-b border-line px-3 py-2.5 sm:px-4">
                    <button onClick={() => setSelectedId(null)} className="icon-btn -ml-1 md:hidden" aria-label="Volver">
                      <ChevronLeft className="size-4" />
                    </button>
                    <Avatar name={selectedConversation?.contactName} src={selectedConversation?.avatarUrl} size="sm" />
                    <div className="min-w-0 flex-1">
                      <p className="truncate text-[12.5px] font-bold text-ink">{selectedConversation?.contactName}</p>
                      <p className="text-[10px] text-muted">
                        {selectedConversation?.contactPhone ?? 'WhatsApp'}
                        {selectedConversation?.assignedUserName ? ` · ${selectedConversation.assignedUserName}` : ''}
                      </p>
                    </div>
                    <div className="flex items-center gap-1">
                      <Badge tone={selectedConversation?.status === 'Human' ? 'amber' : selectedConversation?.status === 'Closed' ? 'gray' : 'violet'}>
                        {conversationStatusLabels[selectedConversation?.status ?? 'Bot'] ?? selectedConversation?.status}
                      </Badge>
                      {selectedConversation?.status !== 'Human' && selectedConversation?.status !== 'Closed' && (
                        <button onClick={() => handoffMutation.mutate()} className="icon-btn border border-line bg-white text-amber-600" aria-label="Tomar conversación" title="Tomar conversación">
                          <Handshake className="size-4" />
                        </button>
                      )}
                      {selectedConversation?.status === 'Closed' ? (
                        <button onClick={() => statusMutation.mutate('reopen')} className="icon-btn border border-line bg-white text-emerald-600" aria-label="Reabrir" title="Reabrir con el bot">
                          <RefreshCw className="size-4" />
                        </button>
                      ) : (
                        <button onClick={() => statusMutation.mutate('close')} className="icon-btn border border-line bg-white text-muted" aria-label="Cerrar" title="Cerrar conversación">
                          <CheckCheck className="size-4" />
                        </button>
                      )}
                    </div>
                  </div>

                  <div ref={scrollRef} className="scroll-thin flex-1 space-y-2 overflow-y-auto bg-canvas/60 px-3 py-3 sm:px-4">
                    {detail.messages.map((message) => (
                      <Bubble key={message.id} message={message} />
                    ))}
                  </div>

                  <div className="border-t border-line p-2.5 sm:p-3">
                    {selectedConversation?.status === 'Closed' && (
                      <p className="mb-2 rounded-lg bg-amber-50 px-2.5 py-1.5 text-[10.5px] text-amber-800">Esta conversación está cerrada. Al enviar un mensaje se reabrirá con un asesor.</p>
                    )}
                    <div className="flex items-end gap-2">
                      <Textarea
                        value={draft}
                        onChange={(event) => setDraft(event.target.value)}
                        onKeyDown={(event) => {
                          if (event.key === 'Enter' && !event.shiftKey) {
                            event.preventDefault()
                            if (draft.trim()) sendMutation.mutate()
                          }
                        }}
                        rows={1}
                        placeholder="Escribe una respuesta…"
                        className="max-h-24 min-h-[42px] flex-1 resize-none py-2.5"
                      />
                      <Button onClick={() => sendMutation.mutate()} loading={sendMutation.isPending} disabled={!draft.trim()} className="shrink-0">
                        <Send className="size-4" />
                      </Button>
                    </div>
                    <p className="mt-1 text-[9.5px] text-muted">Enter envía · Shift + Enter agrega una línea</p>
                  </div>
                </>
              )}
            </div>
          </div>
        </div>
      )}

      {tab === 'automation' && (
        <div className="mt-3 grid gap-4 xl:grid-cols-[1fr_400px]">
          <div className="card overflow-hidden">
            <div className="flex items-center justify-between gap-2 border-b border-line p-4">
              <div>
                <p className="text-[13px] font-bold text-ink">Preguntas frecuentes</p>
                <p className="text-[10.5px] text-muted">El bot responde automáticamente según estas preguntas.</p>
              </div>
              <Button size="sm" onClick={() => openFaq()}><Plus className="size-3.5" /> Agregar</Button>
            </div>
            {faqsLoading ? (
              <PageLoader label="Cargando preguntas…" />
            ) : (faqs?.length ?? 0) === 0 ? (
              <EmptyState
                title="Sin preguntas frecuentes"
                description="Agrega las preguntas que más te hacen para responderlas al instante."
                icon={<CircleHelp className="size-5" />}
                action={<Button size="sm" onClick={() => openFaq()}><Plus className="size-3.5" /> Agregar pregunta</Button>}
              />
            ) : (
              <div className="divide-y divide-line">
                {faqs?.map((faq) => (
                  <div key={faq.id} className="px-4 py-3">
                    <div className="flex items-start gap-2">
                      <span className="mt-0.5 flex size-7 shrink-0 items-center justify-center rounded-lg bg-brand-50 text-brand-600"><CircleHelp className="size-3.5" /></span>
                      <div className="min-w-0 flex-1">
                        <div className="flex flex-wrap items-center gap-1.5">
                          <p className="text-[12px] font-semibold text-ink">{faq.question}</p>
                          <Badge tone={faq.isActive ? 'green' : 'gray'}>{faq.isActive ? 'Activa' : 'Inactiva'}</Badge>
                          <span className="text-[9.5px] text-muted">Prioridad {faq.priority}</span>
                        </div>
                        <p className="mt-0.5 line-clamp-2 text-[11px] text-muted">{faq.answer}</p>
                        {faq.keywords && <p className="mt-1 text-[9.5px] text-brand-500">Palabras: {faq.keywords}</p>}
                      </div>
                      <div className="flex shrink-0 gap-1">
                        <button onClick={() => openFaq(faq)} className="icon-btn border border-line bg-white" aria-label="Editar"><Pencil className="size-3.5" /></button>
                        <button onClick={() => setDeletingFaq(faq)} className="icon-btn border border-line bg-white text-rose-500" aria-label="Eliminar"><Trash2 className="size-3.5" /></button>
                      </div>
                    </div>
                  </div>
                ))}
              </div>
            )}
          </div>

          <div className="space-y-4">
            <div className="card overflow-hidden">
              <div className="flex items-center gap-2 border-b border-line p-4">
                <Bot className="size-4 text-brand-500" />
                <div>
                  <p className="text-[12.5px] font-bold text-ink">Probar el asistente</p>
                  <p className="text-[10px] text-muted">Simula un mensaje de cliente sin enviar WhatsApp.</p>
                </div>
              </div>
              <div className="space-y-2.5 p-4">
                {simReply && (
                  <div className="space-y-2">
                    <div className="ml-auto max-w-[90%] rounded-2xl rounded-br-md bg-brand-600 px-3 py-2 text-[11.5px] text-white">
                      {simInput || 'Tu mensaje de prueba'}
                    </div>
                    <div className="max-w-[92%] rounded-2xl rounded-bl-md border border-line bg-white px-3 py-2">
                      <p className="whitespace-pre-line text-[11.5px] text-ink">{simReply.reply}</p>
                      <div className="mt-1.5 flex flex-wrap items-center gap-1">
                        <Badge tone="violet">{intentLabels[simReply.intent] ?? simReply.intent}</Badge>
                        {simReply.handoff && <Badge tone="amber"><UserCheck className="size-3" /> Handoff</Badge>}
                        {simReply.products.length > 0 && <Badge tone="gray">{simReply.products.length} productos</Badge>}
                        {simReply.documentUrl && <Badge tone="gray"><FileText className="size-3" /> {simReply.documentFileName ?? 'documento'}</Badge>}
                      </div>
                      {simReply.documentUrl && (
                        <p className="mt-1.5 rounded-lg bg-canvas px-2 py-1 text-[9.5px] text-muted">📎 Se enviaría el PDF del menú como documento de WhatsApp.</p>
                      )}
                    </div>
                  </div>
                )}
                <div className="flex gap-1.5">
                  <Input value={simInput} onChange={(event) => setSimInput(event.target.value)} placeholder="Ej. ¿Tienen camisetas?" onKeyDown={(event) => event.key === 'Enter' && simInput.trim() && simulate.mutate()} />
                  <Button size="sm" onClick={() => simulate.mutate()} loading={simulate.isPending} disabled={!simInput.trim()}><TestTube2 className="size-4" /></Button>
                </div>
                <div className="flex flex-wrap gap-1.5">
                  {['Hola', '¿Cuál es el horario?', 'Muéstrame el menú', '¿Tienen camisetas?', '¿Dónde están?', '¿Cómo pago?'].map((example) => (
                    <button key={example} onClick={() => setSimInput(example)} className="rounded-full border border-line px-2 py-1 text-[9.5px] font-medium text-muted hover:border-brand-200 hover:text-brand-700">
                      {example}
                    </button>
                  ))}
                </div>
              </div>
            </div>

            <div className="card p-4">
              <p className="text-[12px] font-semibold text-ink">Qué puede responder el bot</p>
              <ul className="mt-2 space-y-1.5 text-[11px] text-muted">
                <li className="flex items-start gap-1.5"><CheckCheck className="mt-0.5 size-3 shrink-0 text-emerald-500" /> Menú del negocio o PDF cuando lo piden</li>
                <li className="flex items-start gap-1.5"><CheckCheck className="mt-0.5 size-3 shrink-0 text-emerald-500" /> Precios, stock y productos del catálogo</li>
                <li className="flex items-start gap-1.5"><CheckCheck className="mt-0.5 size-3 shrink-0 text-emerald-500" /> Horarios, ubicación y métodos de pago</li>
                <li className="flex items-start gap-1.5"><CheckCheck className="mt-0.5 size-3 shrink-0 text-emerald-500" /> Preguntas frecuentes con prioridad</li>
                <li className="flex items-start gap-1.5"><CheckCheck className="mt-0.5 size-3 shrink-0 text-emerald-500" /> Transferencia a un asesor humano cuando hace falta</li>
              </ul>
            </div>
          </div>
        </div>
      )}

      {tab === 'menu' && (
        <div className="mt-3 grid gap-4 xl:grid-cols-[1fr_380px]">
          <div className="card overflow-hidden">
            <div className="flex items-center justify-between gap-2 border-b border-line p-4">
              <div>
                <p className="text-[13px] font-bold text-ink">Menú del negocio</p>
                <p className="text-[10.5px] text-muted">El chatbot responde con tu menú cuando el cliente pregunta por la carta, platos o bebidas.</p>
              </div>
              <Button size="sm" onClick={() => openCategory()}><Plus className="size-3.5" /> Categoría</Button>
            </div>
            {menuLoading ? (
              <PageLoader label="Cargando menú…" />
            ) : (menu?.categories.length ?? 0) === 0 ? (
              <EmptyState
                title="Aún no tienes menú"
                description="Crea categorías como Entradas, Platos fuertes o Bebidas y agrega sus ítems con precio."
                icon={<UtensilsCrossed className="size-5" />}
                action={<Button size="sm" onClick={() => openCategory()}><Plus className="size-3.5" /> Agregar categoría</Button>}
              />
            ) : (
              <div className="divide-y divide-line">
                {menu?.categories.map((category) => (
                  <div key={category.id} className="p-4">
                    <div className="flex items-start gap-2">
                      <div className="min-w-0 flex-1">
                        <div className="flex flex-wrap items-center gap-1.5">
                          <p className="text-[12.5px] font-bold text-ink">{category.name}</p>
                          <Badge tone={category.isActive ? 'green' : 'gray'}>{category.isActive ? 'Activa' : 'Oculta'}</Badge>
                          <span className="text-[9.5px] text-muted">{category.items.length} ítems</span>
                        </div>
                        {category.description && <p className="mt-0.5 text-[10.5px] text-muted">{category.description}</p>}
                      </div>
                      <div className="flex shrink-0 gap-1">
                        <button onClick={() => openItem(category.id)} className="icon-btn border border-line bg-white text-brand-600" aria-label="Agregar ítem" title="Agregar ítem"><Plus className="size-3.5" /></button>
                        <button onClick={() => openCategory(category)} className="icon-btn border border-line bg-white" aria-label="Editar categoría" title="Editar categoría"><Pencil className="size-3.5" /></button>
                        <button onClick={() => setDeletingCat(category)} className="icon-btn border border-line bg-white text-rose-500" aria-label="Eliminar categoría" title="Eliminar categoría"><Trash2 className="size-3.5" /></button>
                      </div>
                    </div>
                    {category.items.length === 0 ? (
                      <button onClick={() => openItem(category.id)} className="mt-2.5 w-full rounded-lg border border-dashed border-line px-3 py-2 text-[10.5px] font-semibold text-muted hover:border-brand-200 hover:text-brand-700">
                        + Agregar el primer ítem
                      </button>
                    ) : (
                      <div className="mt-2.5 divide-y divide-line/70 rounded-lg border border-line">
                        {category.items.map((item) => (
                          <div key={item.id} className="flex items-start gap-2 px-2.5 py-2">
                            <div className="min-w-0 flex-1">
                              <div className="flex flex-wrap items-center gap-1.5">
                                <p className="text-[11.5px] font-semibold text-ink">{item.name}</p>
                                {!item.isAvailable && <Badge tone="amber">Agotado</Badge>}
                                {item.tags && <span className="text-[9.5px] text-brand-500">{item.tags}</span>}
                              </div>
                              {item.description && <p className="mt-0.5 text-[10px] text-muted">{item.description}</p>}
                            </div>
                            <p className="shrink-0 text-[11.5px] font-bold text-ink">{money(item.price, symbol)}</p>
                            <div className="flex shrink-0 gap-1">
                              <button onClick={() => openItem(category.id, item)} className="icon-btn size-7 border border-line bg-white" aria-label="Editar ítem" title="Editar ítem"><Pencil className="size-3" /></button>
                              <button onClick={() => setDeletingItem(item)} className="icon-btn size-7 border border-line bg-white text-rose-500" aria-label="Eliminar ítem" title="Eliminar ítem"><Trash2 className="size-3" /></button>
                            </div>
                          </div>
                        ))}
                      </div>
                    )}
                  </div>
                ))}
              </div>
            )}
          </div>

          <div className="space-y-4">
            <div className="card p-4">
              <div className="flex items-center gap-2">
                <Bot className="size-4 text-brand-500" />
                <div>
                  <p className="text-[12.5px] font-bold text-ink">Respuesta del chatbot</p>
                  <p className="text-[10px] text-muted">Controla cómo responde cuando piden el menú.</p>
                </div>
              </div>
              <div className="mt-3 space-y-2.5">
                <Toggle checked={menuForm.menuEnabled} onChange={(value) => setMenuForm((current) => ({ ...current, menuEnabled: value }))} label="Responder con el menú" description='Detecta preguntas como "menú", "carta" o "¿qué tienen para comer?".' />
                <Toggle checked={menuForm.sendMenuPdf} onChange={(value) => setMenuForm((current) => ({ ...current, sendMenuPdf: value }))} label="Enviar el PDF del menú" description="Si hay un PDF configurado, lo envía como documento de WhatsApp." />
                <Field label="Mensaje que acompaña el PDF">
                  <Textarea value={menuForm.menuPdfCaption} onChange={(event) => setMenuForm((current) => ({ ...current, menuPdfCaption: event.target.value }))} rows={2} placeholder="Este es nuestro menú 📋" />
                </Field>
                <Button size="sm" className="w-full" onClick={() => saveMenuSettings.mutate()} loading={saveMenuSettings.isPending}>Guardar ajustes</Button>
              </div>
            </div>

            <div className="card p-4">
              <div className="flex items-center gap-2">
                <FileText className="size-4 text-brand-500" />
                <div>
                  <p className="text-[12.5px] font-bold text-ink">PDF del menú</p>
                  <p className="text-[10px] text-muted">Súbelo (máx. 5 MB) o pega un enlace público.</p>
                </div>
              </div>
              <div className="mt-3 space-y-2.5">
                {menu?.pdfUrl ? (
                  <div className="rounded-lg border border-line bg-canvas p-2.5">
                    <div className="flex items-center gap-2">
                      <FileText className="size-4 shrink-0 text-brand-500" />
                      <div className="min-w-0 flex-1">
                        <p className="truncate text-[11px] font-semibold text-ink">{menu.pdfFileName || 'menu.pdf'}</p>
                        <p className="text-[9.5px] text-muted">
                          {menu.pdfMode === 'uploaded' ? 'Subido al sistema' : 'Enlace externo'}
                          {menu.pdfSizeBytes ? ` · ${(menu.pdfSizeBytes / 1024).toFixed(0)} KB` : ''}
                        </p>
                      </div>
                      <CopyButton value={menu.pdfUrl} />
                    </div>
                    <div className="mt-2 flex gap-1.5">
                      <a href={menu.pdfUrl} target="_blank" rel="noreferrer" className="flex flex-1 items-center justify-center gap-1 rounded-lg border border-line bg-white px-2 py-1.5 text-[10px] font-semibold text-ink hover:bg-brand-50">
                        <Download className="size-3" /> Ver PDF
                      </a>
                      <Button variant="secondary" size="sm" className="flex-1" onClick={() => deleteMenuPdf.mutate()} loading={deleteMenuPdf.isPending}>
                        <Trash2 className="size-3" /> Quitar
                      </Button>
                    </div>
                  </div>
                ) : (
                  <p className="rounded-lg bg-canvas px-2.5 py-2 text-[10px] text-muted">Sin PDF configurado. El bot responderá con el menú escrito.</p>
                )}

                <input
                  ref={fileInputRef}
                  type="file"
                  accept="application/pdf,.pdf"
                  className="hidden"
                  onChange={(event) => {
                    const file = event.target.files?.[0]
                    if (file) uploadMenuPdf.mutate(file)
                    event.target.value = ''
                  }}
                />
                <Button variant="secondary" size="sm" className="w-full" onClick={() => fileInputRef.current?.click()} loading={uploadMenuPdf.isPending}>
                  <Upload className="size-3.5" /> {menu?.pdfMode === 'uploaded' ? 'Reemplazar PDF' : 'Subir PDF'}
                </Button>
                <div className="flex items-center gap-2 text-[9.5px] text-muted"><span className="h-px flex-1 bg-line" /> o usa un enlace <span className="h-px flex-1 bg-line" /></div>
                <Input value={pdfUrl} onChange={(event) => setPdfUrl(event.target.value)} placeholder="https://tu-dominio.com/menu.pdf" disabled={menu?.pdfMode === 'uploaded'} />
                <Button variant="secondary" size="sm" className="w-full" onClick={() => saveMenuPdfUrl.mutate()} loading={saveMenuPdfUrl.isPending} disabled={!pdfUrl.trim() || menu?.pdfMode === 'uploaded'}>
                  Guardar enlace
                </Button>
                {menu?.pdfMode === 'uploaded' && <p className="text-[9.5px] text-muted">Para usar un enlace externo, quita primero el PDF subido.</p>}
              </div>
            </div>

            <div className="card p-4">
              <p className="flex items-center gap-1.5 text-[11.5px] font-semibold text-ink"><UtensilsCrossed className="size-3.5 text-brand-500" /> Cómo responderá el bot</p>
              <ul className="mt-2 space-y-1.5 text-[10.5px] leading-relaxed text-muted">
                <li>• Con <b>Enviar el PDF activo</b> y un PDF configurado, manda el documento con tu mensaje.</li>
                <li>• Sin PDF, arma un mensaje con tus categorías, precios y descripciones.</li>
                <li>• Los ítems marcados como <b>agotados</b> se omiten de la respuesta.</li>
                <li>• También pasa el menú como contexto a la IA para responder preguntas libres.</li>
                <li>• Prueba con “Muéstrame el menú” en <b>Automatización → Probar el asistente</b>.</li>
              </ul>
            </div>
          </div>
        </div>
      )}

      {tab === 'settings' && (
        <div className="mt-3 grid gap-4 xl:grid-cols-[1fr_360px]">
          <div className="card p-4 sm:p-5">
            <div className="mb-4 flex items-start justify-between gap-3">
              <div>
                <p className="text-[13px] font-bold text-ink">Conexión con Meta Cloud API</p>
                <p className="text-[10.5px] text-muted">Configura tus credenciales oficiales de WhatsApp Business.</p>
              </div>
              <Badge tone={account?.isEnabled ? 'green' : 'amber'}>{account?.isEnabled ? 'Activo' : 'Desactivado'}</Badge>
            </div>

            <div className="mb-4 rounded-xl border border-line bg-canvas p-3">
              <p className="flex items-center gap-1.5 text-[11px] font-bold text-ink"><Plug className="size-3.5 text-brand-500" /> Cómo conectar en 4 pasos</p>
              <ol className="mt-2 space-y-1.5 text-[10.5px] leading-relaxed text-muted">
                <li><b className="text-ink">1.</b> En <a href="https://developers.facebook.com/apps/" target="_blank" rel="noreferrer" className="inline-flex items-center gap-0.5 font-semibold text-brand-600 hover:underline">Meta Developers <ExternalLink className="size-2.5" /></a> → tu app → WhatsApp → Configuración, copia el <b className="text-ink">Phone Number ID</b>, el <b className="text-ink">WABA ID</b>, un <b className="text-ink">Access Token</b> permanente y el <b className="text-ink">App Secret</b>.</li>
                <li><b className="text-ink">2.</b> Pega los datos aquí y pulsa <b className="text-ink">Probar conexión con Meta</b> antes de guardar.</li>
                <li><b className="text-ink">3.</b> En Meta → WhatsApp → Configuración → Webhook, pega la <b className="text-ink">Callback URL</b> y el <b className="text-ink">Verify token</b> de la columna derecha.</li>
                <li><b className="text-ink">4.</b> Guarda, activa la conexión y pulsa <b className="text-ink">Suscribir webhook</b> + <b className="text-ink">Enviar prueba</b>.</li>
              </ol>
            </div>

            <div className="grid gap-3 sm:grid-cols-2">
              <Field label="WABA ID">
                <Input value={accountForm.wabaId} onChange={(event) => setAccountForm((current) => ({ ...current, wabaId: event.target.value }))} placeholder="WhatsApp Business Account ID" />
              </Field>
              <Field label="Phone Number ID">
                <Input value={accountForm.phoneNumberId} onChange={(event) => setAccountForm((current) => ({ ...current, phoneNumberId: event.target.value }))} placeholder="Identificador del número" />
              </Field>
              <Field label="Número visible">
                <Input value={accountForm.displayPhoneNumber} onChange={(event) => setAccountForm((current) => ({ ...current, displayPhoneNumber: event.target.value }))} placeholder="+57 300 000 0000" />
              </Field>
              <Field label="Access Token" hint={account?.hasToken ? 'Ya hay un token guardado. Déjalo vacío para conservarlo.' : 'Token permanente de Meta.'}>
                <Input type="password" value={accountForm.accessToken} onChange={(event) => setAccountForm((current) => ({ ...current, accessToken: event.target.value }))} placeholder={account?.hasToken ? '••••••••' : 'EAAG…'} />
              </Field>
              <Field label="App Secret" hint={account?.hasAppSecret ? 'Ya hay un secreto guardado. Déjalo vacío para conservarlo.' : 'Secreto de la app de Meta para validar la firma del webhook.'}>
                <Input type="password" value={accountForm.appSecret} onChange={(event) => setAccountForm((current) => ({ ...current, appSecret: event.target.value }))} placeholder={account?.hasAppSecret ? '••••••••' : 'Meta app secret'} />
              </Field>
            </div>

            <div className="mt-3 flex flex-col gap-2 sm:flex-row sm:items-center">
              <Button variant="secondary" size="sm" onClick={() => testMeta.mutate()} loading={testMeta.isPending} disabled={!accountForm.phoneNumberId.trim()}>
                <Plug className="size-3.5" /> Probar conexión con Meta
              </Button>
              <p className="text-[10px] text-muted">Valida el Phone Number ID y el Access Token contra la API de Meta.</p>
            </div>
            {metaTest && (
              <div className={cn('mt-3 rounded-xl border p-3 text-[10.5px]', metaTest.ok ? 'border-emerald-200 bg-emerald-50 text-emerald-900' : 'border-rose-200 bg-rose-50 text-rose-700')}>
                {metaTest.ok ? (
                  <>
                    <p className="flex items-center gap-1.5 font-semibold"><CircleCheck className="size-3.5" /> Conexión verificada con Meta</p>
                    <div className="mt-1.5 grid gap-1 sm:grid-cols-2">
                      <span><b>Número:</b> {metaTest.displayPhoneNumber ?? '—'}</span>
                      <span><b>Nombre verificado:</b> {metaTest.verifiedName ?? '—'}</span>
                      <span><b>Calidad:</b> {metaTest.qualityRating ?? '—'}</span>
                      <span><b>Webhook:</b> {metaTest.webhookSubscribed === true ? 'Suscrito' : metaTest.webhookSubscribed === false ? 'Sin suscribir' : 'No verificado'}</span>
                    </div>
                    {metaTest.webhookSubscribed === false && (
                      <p className="mt-1.5">Tu app aún no está suscrita al WABA. Usa el botón <b>Suscribir webhook</b> de la columna derecha después de guardar.</p>
                    )}
                  </>
                ) : (
                  <>
                    <p className="flex items-center gap-1.5 font-semibold"><CircleAlert className="size-3.5" /> No se pudo conectar con Meta</p>
                    <p className="mt-1 whitespace-pre-line">{metaTest.error}</p>
                  </>
                )}
              </div>
            )}

            <div className="mt-4 space-y-3 rounded-xl border border-line p-3.5">
              <Toggle checked={accountForm.isEnabled} onChange={(value) => setAccountForm((current) => ({ ...current, isEnabled: value }))} label="Conexión activa" description="Envía y recibe mensajes reales a través de Meta." />
              <Toggle checked={accountForm.autoReplyEnabled} onChange={(value) => setAccountForm((current) => ({ ...current, autoReplyEnabled: value }))} label="Respuestas automáticas" description="Responde sin intervención humana." />
              <Toggle checked={accountForm.productLookupEnabled} onChange={(value) => setAccountForm((current) => ({ ...current, productLookupEnabled: value }))} label="Consulta de productos" description="Busca precios y stock en tu catálogo." />
              <Toggle checked={accountForm.aiEnabled} onChange={(value) => setAccountForm((current) => ({ ...current, aiEnabled: value }))} label="Asistente con IA" description={account?.aiKeySource === 'tenant' ? 'Usando la API key del negocio.' : account?.aiKeySource === 'server' ? 'Usando la API key del servidor.' : 'Configura una API key de IA para activarlo.'} />
            </div>

            <div className="mt-4 space-y-3">
              <div className="grid gap-3 sm:grid-cols-2">
                <Field label="Mensaje de bienvenida">
                  <Textarea value={accountForm.welcomeMessage} onChange={(event) => setAccountForm((current) => ({ ...current, welcomeMessage: event.target.value }))} rows={3} />
                </Field>
                <Field label="Mensaje de respaldo">
                  <Textarea value={accountForm.fallbackMessage} onChange={(event) => setAccountForm((current) => ({ ...current, fallbackMessage: event.target.value }))} rows={3} />
                </Field>
              </div>
              <Field label="Mensaje de transferencia a asesor">
                <Textarea value={accountForm.handoffMessage} onChange={(event) => setAccountForm((current) => ({ ...current, handoffMessage: event.target.value }))} rows={2} />
              </Field>
              <div className="grid gap-3 sm:grid-cols-2">
                <Field label="Horarios (texto)">
                  <Input value={accountForm.businessHoursText} onChange={(event) => setAccountForm((current) => ({ ...current, businessHoursText: event.target.value }))} placeholder="Lun a sáb 9:00 - 19:00" />
                </Field>
                <Field label="Ubicación (texto)">
                  <Input value={accountForm.locationText} onChange={(event) => setAccountForm((current) => ({ ...current, locationText: event.target.value }))} placeholder="Cra 10 #20-30, Bogotá" />
                </Field>
                <Field label="Métodos de pago (texto)">
                  <Input value={accountForm.paymentMethodsText} onChange={(event) => setAccountForm((current) => ({ ...current, paymentMethodsText: event.target.value }))} placeholder="Efectivo, Nequi, tarjeta" />
                </Field>
                <Field label="Servicios (texto)">
                  <Input value={accountForm.servicesText} onChange={(event) => setAccountForm((current) => ({ ...current, servicesText: event.target.value }))} placeholder="Domicilios, asesoría personalizada" />
                </Field>
              </div>
            <div className="mt-4 space-y-3 rounded-xl border border-brand-100 bg-brand-50/40 p-3.5">
              <div className="flex items-center gap-2">
                <Sparkles className="size-4 text-brand-600" />
                <div>
                  <p className="text-[12px] font-bold text-ink">Asistente IA personalizado</p>
                  <p className="text-[10px] text-muted">Conecta la API de IA del negocio. Si no hay key propia, se usa la del servidor cuando exista.</p>
                </div>
              </div>
              <div className="grid gap-3 sm:grid-cols-2">
                <Field label="Proveedor">
                  <Select value={accountForm.aiProvider} onChange={(event) => setAccountForm((current) => ({ ...current, aiProvider: event.target.value }))}>
                    <option value="openai">OpenAI / compatible</option>
                    <option value="azure">Azure OpenAI</option>
                    <option value="custom">Otro compatible</option>
                  </Select>
                </Field>
                <Field label="URL base de la API" hint="Déjala vacía para usar la del servidor.">
                  <Input value={accountForm.aiBaseUrl} onChange={(event) => setAccountForm((current) => ({ ...current, aiBaseUrl: event.target.value }))} placeholder="https://api.openai.com/v1" />
                </Field>
                <Field label="API key de IA" hint={account?.aiKeySource === 'tenant' ? 'Ya hay una key propia guardada. Déjala vacía para conservarla.' : account?.aiKeySource === 'server' ? 'Usando la key del servidor. Puedes reemplazarla por la tuya.' : 'Aún no hay key de IA configurada.'}>
                  <Input type="password" value={accountForm.aiApiKey} onChange={(event) => setAccountForm((current) => ({ ...current, aiApiKey: event.target.value }))} placeholder={account?.hasTenantAiKey ? '••••••••' : 'sk-…'} />
                </Field>
                <Field label="Modelo">
                  <Input value={accountForm.aiModel} onChange={(event) => setAccountForm((current) => ({ ...current, aiModel: event.target.value }))} placeholder="gpt-4o-mini" />
                </Field>
                <Field label="Temperatura" hint="0 = preciso · 2 = creativo.">
                  <Input inputMode="decimal" value={accountForm.aiTemperature} onChange={(event) => setAccountForm((current) => ({ ...current, aiTemperature: event.target.value }))} placeholder="0.3" />
                </Field>
                <Field label="Máximo de tokens" hint="Entre 50 y 2000.">
                  <Input inputMode="numeric" value={accountForm.aiMaxTokens} onChange={(event) => setAccountForm((current) => ({ ...current, aiMaxTokens: event.target.value }))} placeholder="350" />
                </Field>
                <Field label="Idioma">
                  <Input value={accountForm.aiLanguage} onChange={(event) => setAccountForm((current) => ({ ...current, aiLanguage: event.target.value }))} placeholder="es" />
                </Field>
                <Field label="Tono de marca">
                  <Input value={accountForm.aiTone} onChange={(event) => setAccountForm((current) => ({ ...current, aiTone: event.target.value }))} placeholder="cercano, profesional, paisa…" />
                </Field>
              </div>
              <Toggle checked={accountForm.clearAiApiKey} onChange={(value) => setAccountForm((current) => ({ ...current, clearAiApiKey: value }))} label="Eliminar la API key propia" description="Vuelve a usar la key del servidor si existe." />
              <Field label="Instrucciones del asistente (system prompt)" hint="Personalidad, reglas y límites del bot.">
                <Textarea value={accountForm.systemPrompt} onChange={(event) => setAccountForm((current) => ({ ...current, systemPrompt: event.target.value }))} rows={4} placeholder="Eres el asistente de…" />
              </Field>
            </div>

            <div className="mt-4 space-y-3 rounded-xl border border-line p-3.5">
              <div className="flex items-center gap-2">
                <ShieldCheck className="size-4 text-emerald-600" />
                <div>
                  <p className="text-[12px] font-bold text-ink">Protección anti-bloqueo</p>
                  <p className="text-[10px] text-muted">Reglas para cuidar la calidad del número de WhatsApp.</p>
                </div>
              </div>
              <Toggle checked={accountForm.respect24HourWindow} onChange={(value) => setAccountForm((current) => ({ ...current, respect24HourWindow: value }))} label="Respetar la ventana de 24 horas" description="No envía mensajes libres fuera de la conversación del cliente." />
              <Toggle checked={accountForm.aiFallbackToHuman} onChange={(value) => setAccountForm((current) => ({ ...current, aiFallbackToHuman: value }))} label="Transferir a humano si la IA falla" description="Evita dejar al cliente sin respuesta." />
              <div className="grid gap-3 sm:grid-cols-2">
                <Field label="Respuestas automáticas por hora" hint="0 = sin límite. Recomendado: 20–30.">
                  <Input inputMode="numeric" value={accountForm.automatedRepliesPerHour} onChange={(event) => setAccountForm((current) => ({ ...current, automatedRepliesPerHour: event.target.value }))} placeholder="25" />
                </Field>
                <Field label="Palabras de opt-out" hint="Si el cliente las escribe, dejamos de enviar automáticos.">
                  <Input value={accountForm.optOutKeywords} onChange={(event) => setAccountForm((current) => ({ ...current, optOutKeywords: event.target.value }))} placeholder="baja, stop, no molestar" />
                </Field>
              </div>
              <Field label="Palabras para pasar a un asesor">
                <Input value={accountForm.handoffKeywords} onChange={(event) => setAccountForm((current) => ({ ...current, handoffKeywords: event.target.value }))} placeholder="asesor, humano, agente" />
              </Field>
              <Field label="Mensaje de confirmación de opt-out">
                <Textarea value={accountForm.optOutMessage} onChange={(event) => setAccountForm((current) => ({ ...current, optOutMessage: event.target.value }))} rows={2} />
              </Field>
            </div>
            </div>

            <div className="mt-5 flex justify-end border-t border-line pt-4">
              <Button onClick={() => saveAccount.mutate()} loading={saveAccount.isPending} disabled={!accountForm.welcomeMessage.trim() || !accountForm.fallbackMessage.trim() || !accountForm.handoffMessage.trim()}>
                Guardar configuración
              </Button>
            </div>
          </div>

          <div className="space-y-4">
            <div className="card p-4">
              <div className="flex items-center gap-2">
                <Webhook className="size-4 text-brand-500" />
                <p className="text-[12.5px] font-bold text-ink">Webhook de Meta</p>
              </div>
              <p className="mt-1 text-[10.5px] text-muted">Pega estos datos en Meta Developers → WhatsApp → Configuración → Webhook.</p>
              <div className="mt-3 space-y-2">
                <div>
                  <p className="label mb-1 text-[10px] uppercase">Callback URL</p>
                  <div className="flex items-start gap-1.5 rounded-lg border border-line bg-canvas p-2">
                    <p className="min-w-0 flex-1 break-all text-[10px] leading-snug text-ink">{webhook?.webhookUrl ?? '—'}</p>
                    {webhook && <CopyButton value={webhook.webhookUrl} />}
                  </div>
                </div>
                <div>
                  <p className="label mb-1 text-[10px] uppercase">Verify token</p>
                  <div className="flex items-center gap-1.5 rounded-lg border border-line bg-canvas p-2">
                    <p className="min-w-0 flex-1 truncate text-[10px] text-ink">{webhook?.verifyToken ?? account?.verifyToken ?? '—'}</p>
                    {(webhook?.verifyToken || account?.verifyToken) && <CopyButton value={webhook?.verifyToken ?? account?.verifyToken ?? ''} />}
                  </div>
                </div>
                <div className="flex items-center justify-between rounded-lg bg-canvas px-2.5 py-2 text-[10.5px]">
                  <span className="text-muted">Graph API</span>
                  <span className="font-semibold text-ink">{webhook?.graphVersion ?? 'v21.0'}</span>
                </div>
                <div className="flex items-center justify-between rounded-lg bg-canvas px-2.5 py-2 text-[10.5px]">
                  <span className="text-muted">WABA ID</span>
                  <span className="max-w-[60%] truncate font-semibold text-ink">{accountForm.wabaId || 'Sin configurar'}</span>
                </div>
                <Button variant="secondary" size="sm" className="w-full" onClick={() => subscribeWebhook.mutate()} loading={subscribeWebhook.isPending} disabled={!accountForm.wabaId.trim()}>
                  <Plug className="size-3.5" /> Suscribir webhook
                </Button>
                <p className="text-[10px] leading-snug text-muted">Suscribe la app al WABA para recibir mensajes entrantes. Si cambiaste el WABA ID o el token, guarda primero los cambios.</p>
                <Button variant="secondary" size="sm" className="w-full" onClick={() => generateToken.mutate()} loading={generateToken.isPending}>
                  <RefreshCw className="size-3.5" /> Generar nuevo token
                </Button>
              </div>
            </div>

            <div className="card p-4">
              <div className="flex items-center gap-2">
                <TestTube2 className="size-4 text-brand-500" />
                <p className="text-[12.5px] font-bold text-ink">Enviar mensaje de prueba</p>
              </div>
              <p className="mt-1 text-[10.5px] text-muted">Sin credenciales, el mensaje se registra como simulado.</p>
              <div className="mt-2.5 space-y-2">
                <Input value={testTo} onChange={(event) => setTestTo(event.target.value)} placeholder="Número destino · +57300…" />
                <Input value={testMessage} onChange={(event) => setTestMessage(event.target.value)} placeholder="Hola, esta es una prueba" />
                <Button size="sm" className="w-full" onClick={() => testSend.mutate()} loading={testSend.isPending} disabled={!testTo.trim() || !testMessage.trim()}>
                  <Send className="size-3.5" /> Enviar prueba
                </Button>
              </div>
            </div>

            <div className="card p-4">
              <div className="flex items-center gap-2">
                <ShieldCheck className="size-4 text-emerald-600" />
                <p className="text-[12.5px] font-bold text-ink">Diagnóstico de la conexión</p>
              </div>
              <div className="mt-2.5 space-y-1.5 text-[10.5px]">
                <div className="flex items-center justify-between"><span className="text-muted">Meta Cloud API</span><Badge tone={diagnostics?.metaConfigured ? 'green' : 'amber'}>{diagnostics?.metaConfigured ? 'Listo' : 'Pendiente'}</Badge></div>
                <div className="flex items-center justify-between"><span className="text-muted">Firma del webhook</span><Badge tone={diagnostics?.signatureConfigured ? 'green' : 'amber'}>{diagnostics?.signatureConfigured ? 'Verificada' : 'Sin App Secret'}</Badge></div>
                <div className="flex items-center justify-between"><span className="text-muted">IA</span><Badge tone={diagnostics?.aiConfigured ? 'violet' : 'gray'}>{diagnostics?.aiKeySource === 'tenant' ? 'Key del negocio' : diagnostics?.aiKeySource === 'server' ? 'Key del servidor' : 'Sin key'}</Badge></div>
              </div>
              {(diagnostics?.recommendations.length ?? 0) > 0 && (
                <ul className="mt-2 space-y-1 rounded-lg bg-amber-50 p-2 text-[10px] text-amber-800">
                  {diagnostics!.recommendations.map((recommendation) => <li key={recommendation}>• {recommendation}</li>)}
                </ul>
              )}
            </div>

            <div className="card p-4">
              <div className="flex items-center gap-2">
                <KeyRound className="size-4 text-brand-500" />
                <p className="text-[12.5px] font-bold text-ink">Probar la IA</p>
              </div>
              <p className="mt-1 text-[10.5px] text-muted">Hace una llamada real al proveedor con la configuración guardada.</p>
              <div className="mt-2.5 space-y-2">
                <Input value={aiPrompt} onChange={(event) => setAiPrompt(event.target.value)} placeholder="Ej. ¿Tienen envío a Medellín?" onKeyDown={(event) => event.key === 'Enter' && testAi.mutate()} />
                <Button size="sm" variant="secondary" className="w-full" onClick={() => testAi.mutate()} loading={testAi.isPending}>
                  <Sparkles className="size-3.5" /> Probar conexión
                </Button>
                {aiTest && (
                  <div className={cn('rounded-lg border p-2 text-[10.5px]', aiTest.ok ? 'border-emerald-200 bg-emerald-50 text-emerald-800' : 'border-rose-200 bg-rose-50 text-rose-700')}>
                    <p className="font-semibold">{aiTest.ok ? `Respuesta · ${aiTest.model ?? 'modelo'}` : 'Error de IA'}</p>
                    <p className="mt-1 whitespace-pre-line">{aiTest.reply || aiTest.error}</p>
                  </div>
                )}
              </div>
            </div>

            <div className="card p-4">
              <p className="flex items-center gap-1.5 text-[11.5px] font-semibold text-ink"><Phone className="size-3.5 text-brand-500" /> Buenas prácticas</p>
              <ul className="mt-2 space-y-1.5 text-[10.5px] leading-relaxed text-muted">
                <li>• Verifica tu número en Meta Business antes de activar la conexión.</li>
                <li>• Respeta la ventana de 24 h: los mensajes proactivos requieren plantilla aprobada.</li>
                <li>• Nunca envíes mensajes masivos sin opt-in; el opt-out se respeta automáticamente.</li>
                <li>• Configura el App Secret para firmar y validar cada webhook.</li>
                <li>• Revisa la bandeja a diario: el handoff humano mejora la conversión.</li>
              </ul>
            </div>
          </div>
        </div>
      )}

      <Modal
        open={faqOpen}
        onClose={() => setFaqOpen(false)}
        title={editingFaq ? 'Editar pregunta' : 'Nueva pregunta frecuente'}
        subtitle="El bot buscará coincidencias en la pregunta, respuesta y palabras clave."
        size="md"
        footer={
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setFaqOpen(false)}>Cancelar</Button>
            <Button onClick={() => saveFaq.mutate()} loading={saveFaq.isPending} disabled={!faqForm.question.trim() || !faqForm.answer.trim()}>Guardar</Button>
          </div>
        }
      >
        <div className="space-y-3">
          <Field label="Pregunta" required>
            <Input value={faqForm.question} onChange={(event) => setFaqForm((current) => ({ ...current, question: event.target.value }))} placeholder="¿Cuál es el horario de atención?" />
          </Field>
          <Field label="Respuesta" required>
            <Textarea value={faqForm.answer} onChange={(event) => setFaqForm((current) => ({ ...current, answer: event.target.value }))} rows={4} placeholder="Atendemos de lunes a sábado…" />
          </Field>
          <Field label="Palabras clave" hint="Sepáralas con comas para mejorar la detección.">
            <Input value={faqForm.keywords} onChange={(event) => setFaqForm((current) => ({ ...current, keywords: event.target.value }))} placeholder="horario, abierto, hora" />
          </Field>
          <Field label="Prioridad" hint="Mayor prioridad se evalúa primero.">
            <Input inputMode="numeric" value={faqForm.priority} onChange={(event) => setFaqForm((current) => ({ ...current, priority: event.target.value }))} />
          </Field>
          <Toggle checked={faqForm.isActive} onChange={(value) => setFaqForm((current) => ({ ...current, isActive: value }))} label="Pregunta activa" />
        </div>
      </Modal>

      <ConfirmDialog
        open={deletingFaq !== null}
        onClose={() => setDeletingFaq(null)}
        onConfirm={() => deletingFaq && deleteFaq.mutate(deletingFaq.id)}
        title="Eliminar pregunta"
        message={`Se eliminará "${deletingFaq?.question ?? ''}" de las respuestas automáticas.`}
        loading={deleteFaq.isPending}
      />

      <Modal
        open={catOpen}
        onClose={() => setCatOpen(false)}
        title={editingCat ? 'Editar categoría' : 'Nueva categoría de menú'}
        subtitle="Agrupa tus platos o productos: Entradas, Platos fuertes, Bebidas…"
        size="sm"
        footer={
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setCatOpen(false)}>Cancelar</Button>
            <Button onClick={() => saveCategory.mutate()} loading={saveCategory.isPending} disabled={!catForm.name.trim()}>Guardar</Button>
          </div>
        }
      >
        <div className="space-y-3">
          <Field label="Nombre" required>
            <Input value={catForm.name} onChange={(event) => setCatForm((current) => ({ ...current, name: event.target.value }))} placeholder="Ej. Platos fuertes" />
          </Field>
          <Field label="Descripción">
            <Input value={catForm.description} onChange={(event) => setCatForm((current) => ({ ...current, description: event.target.value }))} placeholder="Opcional" />
          </Field>
          <Field label="Orden" hint="Un número menor aparece primero.">
            <Input inputMode="numeric" value={catForm.position} onChange={(event) => setCatForm((current) => ({ ...current, position: event.target.value }))} />
          </Field>
          <Toggle checked={catForm.isActive} onChange={(value) => setCatForm((current) => ({ ...current, isActive: value }))} label="Categoría visible para el bot" />
        </div>
      </Modal>

      <Modal
        open={itemOpen}
        onClose={() => setItemOpen(false)}
        title={editingItem ? 'Editar ítem del menú' : 'Nuevo ítem del menú'}
        subtitle="El bot incluye los ítems disponibles con su precio."
        size="md"
        footer={
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setItemOpen(false)}>Cancelar</Button>
            <Button onClick={() => saveItem.mutate()} loading={saveItem.isPending} disabled={!itemForm.name.trim() || !itemForm.categoryId}>Guardar</Button>
          </div>
        }
      >
        <div className="space-y-3">
          <Field label="Categoría" required>
            <Select value={itemForm.categoryId} onChange={(event) => setItemForm((current) => ({ ...current, categoryId: event.target.value }))}>
              <option value="">Selecciona una categoría</option>
              {(menu?.categories ?? []).map((category) => <option key={category.id} value={category.id}>{category.name}</option>)}
            </Select>
          </Field>
          <div className="grid gap-3 sm:grid-cols-2">
            <Field label="Nombre" required>
              <Input value={itemForm.name} onChange={(event) => setItemForm((current) => ({ ...current, name: event.target.value }))} placeholder="Ej. Bandeja paisa" />
            </Field>
            <Field label={`Precio (${symbol})`} required>
              <Input inputMode="decimal" value={itemForm.price} onChange={(event) => setItemForm((current) => ({ ...current, price: event.target.value }))} placeholder="25000" />
            </Field>
          </div>
          <Field label="Descripción">
            <Textarea value={itemForm.description} onChange={(event) => setItemForm((current) => ({ ...current, description: event.target.value }))} rows={2} placeholder="Frijoles, arroz, chicharrón, huevo, plátano, arepa y chorizo." />
          </Field>
          <div className="grid gap-3 sm:grid-cols-2">
            <Field label="Etiquetas" hint="Ej. vegetariano, picante, sin gluten.">
              <Input value={itemForm.tags} onChange={(event) => setItemForm((current) => ({ ...current, tags: event.target.value }))} placeholder="vegetariano" />
            </Field>
            <Field label="Orden" hint="Un número menor aparece primero.">
              <Input inputMode="numeric" value={itemForm.position} onChange={(event) => setItemForm((current) => ({ ...current, position: event.target.value }))} />
            </Field>
          </div>
          <Toggle checked={itemForm.isAvailable} onChange={(value) => setItemForm((current) => ({ ...current, isAvailable: value }))} label="Disponible" description="Si lo desactivas, el bot lo omite del menú." />
        </div>
      </Modal>

      <ConfirmDialog
        open={deletingCat !== null}
        onClose={() => setDeletingCat(null)}
        onConfirm={() => deletingCat && deleteCategory.mutate(deletingCat.id)}
        title="Eliminar categoría"
        message={`Se eliminará "${deletingCat?.name ?? ''}" junto con todos sus ítems.`}
        loading={deleteCategory.isPending}
      />

      <ConfirmDialog
        open={deletingItem !== null}
        onClose={() => setDeletingItem(null)}
        onConfirm={() => deletingItem && deleteItem.mutate(deletingItem.id)}
        title="Eliminar ítem"
        message={`Se eliminará "${deletingItem?.name ?? ''}" del menú.`}
        loading={deleteItem.isPending}
      />

      <div className="mt-4 flex items-center gap-2 text-[10.5px] text-muted">
        <Bot className="size-3" /> Los mensajes simulados no se envían a clientes reales.
      </div>
    </div>
  )
}

function Bubble({ message }: { message: Message }) {
  const outbound = message.direction === 'Outbound'
  return (
    <div className={cn('flex', outbound ? 'justify-end' : 'justify-start')}>
      <div className={cn('max-w-[86%] rounded-2xl px-3 py-2 shadow-sm sm:max-w-[75%]', outbound ? 'rounded-br-md bg-brand-600 text-white' : 'rounded-bl-md border border-line bg-white text-ink')}>
        {message.isAutomated && (
          <span className={cn('mb-1 inline-flex items-center gap-1 rounded-full px-1.5 py-0.5 text-[8.5px] font-bold', outbound ? 'bg-white/15 text-white' : 'bg-brand-50 text-brand-700')}>
            <Bot className="size-2.5" /> Bot{message.intent ? ` · ${intentLabels[message.intent] ?? message.intent}` : ''}
          </span>
        )}
        <p className="whitespace-pre-line text-[11.5px] leading-relaxed">{message.body}</p>
        {message.type === 'document' && message.mediaUrl && (
          <a
            href={message.mediaUrl}
            target="_blank"
            rel="noreferrer"
            className={cn('mt-1.5 inline-flex items-center gap-1 rounded-lg px-2 py-1 text-[9.5px] font-semibold', outbound ? 'bg-white/15 text-white' : 'bg-brand-50 text-brand-700')}
          >
            <FileText className="size-3" /> Ver PDF del menú
          </a>
        )}
        <div className={cn('mt-1 flex items-center justify-end gap-1 text-[8.5px]', outbound ? 'text-white/60' : 'text-muted')}>
          {timeOnly(message.createdAt)}
          {outbound && <CheckCheck className="size-3" />}
        </div>
      </div>
    </div>
  )
}
