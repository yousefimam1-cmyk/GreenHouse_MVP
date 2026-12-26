/* Tiny Vulkan layer for the playtest runner. Unity refuses Vulkan devices of type "CPU" (Mesa lavapipe) with
 * "Forced renderer 21 is not supported"; this layer reports the same device as a discrete GPU. Nothing else is changed.
 * Built and used only by Tests/playtest/play.sh. */
#include <string.h>
#include <vulkan/vulkan.h>
#include <vulkan/vk_layer.h>
#define EXPORT __attribute__((visibility("default")))

static PFN_vkGetInstanceProcAddr nextGipa;
static PFN_vkGetPhysicalDeviceProperties nextProps;
static PFN_vkGetPhysicalDeviceProperties2 nextProps2, nextProps2Khr;
static PFN_vkCreateDevice nextCreateDevice;

static void fix(VkPhysicalDeviceProperties *p) { if (p->deviceType == VK_PHYSICAL_DEVICE_TYPE_CPU) p->deviceType = VK_PHYSICAL_DEVICE_TYPE_DISCRETE_GPU; }
static VKAPI_ATTR void VKAPI_CALL Props(VkPhysicalDevice d, VkPhysicalDeviceProperties *p) { nextProps(d, p); fix(p); }
static VKAPI_ATTR void VKAPI_CALL Props2(VkPhysicalDevice d, VkPhysicalDeviceProperties2 *p) { (nextProps2 ? nextProps2 : nextProps2Khr)(d, p); fix(&p->properties); }

static VKAPI_ATTR VkResult VKAPI_CALL CreateInstance(const VkInstanceCreateInfo *ci, const VkAllocationCallbacks *a, VkInstance *out)
{
    VkLayerInstanceCreateInfo *l = (VkLayerInstanceCreateInfo *)ci->pNext;
    while (l && !(l->sType == VK_STRUCTURE_TYPE_LOADER_INSTANCE_CREATE_INFO && l->function == VK_LAYER_LINK_INFO)) l = (VkLayerInstanceCreateInfo *)l->pNext;
    if (!l) return VK_ERROR_INITIALIZATION_FAILED;
    nextGipa = l->u.pLayerInfo->pfnNextGetInstanceProcAddr;
    l->u.pLayerInfo = l->u.pLayerInfo->pNext;
    PFN_vkCreateInstance create = (PFN_vkCreateInstance)nextGipa(VK_NULL_HANDLE, "vkCreateInstance");
    VkResult r = create(ci, a, out);
    if (r != VK_SUCCESS) return r;
    nextProps = (PFN_vkGetPhysicalDeviceProperties)nextGipa(*out, "vkGetPhysicalDeviceProperties");
    nextProps2 = (PFN_vkGetPhysicalDeviceProperties2)nextGipa(*out, "vkGetPhysicalDeviceProperties2");
    nextProps2Khr = (PFN_vkGetPhysicalDeviceProperties2)nextGipa(*out, "vkGetPhysicalDeviceProperties2KHR");
    nextCreateDevice = (PFN_vkCreateDevice)nextGipa(*out, "vkCreateDevice");
    return r;
}

static PFN_vkGetDeviceProcAddr nextGdpa;
static VKAPI_ATTR PFN_vkVoidFunction VKAPI_CALL Gdpa(VkDevice d, const char *n);
static VKAPI_ATTR VkResult VKAPI_CALL CreateDevice(VkPhysicalDevice pd, const VkDeviceCreateInfo *ci, const VkAllocationCallbacks *a, VkDevice *out)
{
    VkLayerDeviceCreateInfo *l = (VkLayerDeviceCreateInfo *)ci->pNext;
    while (l && !(l->sType == VK_STRUCTURE_TYPE_LOADER_DEVICE_CREATE_INFO && l->function == VK_LAYER_LINK_INFO)) l = (VkLayerDeviceCreateInfo *)l->pNext;
    if (!l) return VK_ERROR_INITIALIZATION_FAILED;
    nextGdpa = l->u.pLayerInfo->pfnNextGetDeviceProcAddr;
    l->u.pLayerInfo = l->u.pLayerInfo->pNext;
    return nextCreateDevice(pd, ci, a, out);
}

static VKAPI_ATTR PFN_vkVoidFunction VKAPI_CALL Gdpa(VkDevice d, const char *n)
{
    if (!strcmp(n, "vkGetDeviceProcAddr")) return (PFN_vkVoidFunction)Gdpa;
    return nextGdpa(d, n);
}
static VKAPI_ATTR PFN_vkVoidFunction VKAPI_CALL Gipa(VkInstance i, const char *n)
{
    if (!strcmp(n, "vkGetInstanceProcAddr")) return (PFN_vkVoidFunction)Gipa;
    if (!strcmp(n, "vkCreateInstance")) return (PFN_vkVoidFunction)CreateInstance;
    if (!strcmp(n, "vkCreateDevice")) return (PFN_vkVoidFunction)CreateDevice;
    if (!strcmp(n, "vkGetDeviceProcAddr")) return (PFN_vkVoidFunction)Gdpa;
    if (!strcmp(n, "vkGetPhysicalDeviceProperties")) return (PFN_vkVoidFunction)Props;
    if (!strcmp(n, "vkGetPhysicalDeviceProperties2") && nextProps2) return (PFN_vkVoidFunction)Props2;
    if (!strcmp(n, "vkGetPhysicalDeviceProperties2KHR") && nextProps2Khr) return (PFN_vkVoidFunction)Props2;
    return nextGipa && i ? nextGipa(i, n) : 0;
}

EXPORT VKAPI_ATTR VkResult VKAPI_CALL vkNegotiateLoaderLayerInterfaceVersion(VkNegotiateLayerInterface *v)
{
    if (v->loaderLayerInterfaceVersion > 2) v->loaderLayerInterfaceVersion = 2;
    v->pfnGetInstanceProcAddr = Gipa; v->pfnGetDeviceProcAddr = Gdpa; v->pfnGetPhysicalDeviceProcAddr = 0;
    return VK_SUCCESS;
}
